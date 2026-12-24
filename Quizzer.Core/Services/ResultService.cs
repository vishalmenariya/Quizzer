using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Services;

public sealed class ResultService : IResultService
{
    private readonly ITestRepository _tests;
    private readonly ITestAttemptRepository _attempts;
    private readonly IUserRepository _users;
    private readonly IAuditService _audit;
    private readonly IClock _clock;

    // Constructor uses 5 DI-injected dependencies (distinct types wired by the container, not manual call-site arguments).
    public ResultService(
        ITestRepository tests,
        ITestAttemptRepository attempts,
        IUserRepository users,
        IAuditService audit,
        IClock clock)
    {
        _tests = tests;
        _attempts = attempts;
        _users = users;
        _audit = audit;
        _clock = clock;
    }

    public async Task<AttemptResultView> GetStudentAttemptResultAsync(Guid studentId, Guid attemptId)
    {
        var student = await FindAuthorizedStudentAsync(studentId, "view attempt results");
        EnsureNotEmpty(attemptId, "Attempt ID", nameof(attemptId));

        var attempt = await _attempts.FindByIdWithAnswersAsync(attemptId)
            ?? throw new AttemptNotFoundException(attemptId);

        attempt.EnsureOwnedBy(student.Id);
        var test = await FindRequiredTestWithDetailsAsync(attempt.TestId);

        await FinalizeIfExpiredOrThrowAsync(attempt, test);

        var totalPoints = test.Questions.Sum(q => q.Points);
        var answeredCount = attempt.Answers.Count(a => a.SelectedOptionId.HasValue);
        var summary = new AttemptSummary(
            attempt.Id,
            test.Id,
            test.Title,
            attempt.Status,
            attempt.Score,
            totalPoints,
            attempt.StartedAtUtc,
            attempt.SubmittedAtUtc,
            answeredCount,
            test.Questions.Count);

        var areAnswersRevealed = test.Schedule.HasEnded(_clock.UtcNow);
        var review = areAnswersRevealed ? BuildAttemptReview(test, attempt) : null;

        return new AttemptResultView(
            summary,
            CalculatePercentage(attempt.Score, totalPoints),
            CalculateTimeTaken(attempt),
            areAnswersRevealed,
            test.Schedule.EndTimeUtc,
            review);
    }

    public async Task<IReadOnlyList<CompletedTestListingItem>> GetCompletedTestsForLeaderboardAsync(Guid studentId)
    {
        var student = await FindAuthorizedStudentAsync(studentId, "view completed tests");
        var tests = await _tests.GetAvailableForStudentsAsync();
        var attempts = await _attempts.GetByStudentIdAsync(student.Id);

        var now = _clock.UtcNow;
        foreach (var attempt in attempts.Where(a => a.Status == AttemptStatus.InProgress))
        {
            var deadline = attempt.Test.Schedule.CalculateEffectiveDeadline(attempt.StartedAtUtc);
            if (now > deadline)
                await AutoSubmitAttemptAsync(attempt, attempt.Test, deadline);
        }

        var attemptsByTest = attempts.ToDictionary(a => a.TestId);

        return tests
            .Where(t => t.Schedule.HasEnded(now))
            .OrderByDescending(t => t.Schedule.EndTimeUtc)
            .Select(t => MapCompletedTestItem(t, attemptsByTest.GetValueOrDefault(t.Id)))
            .ToList();
    }

    public async Task<LeaderboardView> GetLeaderboardAsync(Guid actorId, Guid testId)
    {
        EnsureNotEmpty(testId, "Test ID", nameof(testId));

        var actor = await FindRequiredActiveUserAsync(actorId);
        var test = await FindRequiredTestWithDetailsAsync(testId);
        var now = _clock.UtcNow;

        test.EnsureCanViewLeaderboard(actor, now);

        var attempts = await LoadAndSyncTestAttemptsAsync(test);
        var totalPoints = test.Questions.Sum(q => q.Points);
        var entries = BuildLeaderboardEntries(attempts, totalPoints);

        return new LeaderboardView(test.Id, test.Title, test.GetStatus(now), totalPoints, entries);
    }

    public async Task<TeacherTestReport> GetTeacherTestReportAsync(Guid actorId, Guid testId)
    {
        EnsureNotEmpty(testId, "Test ID", nameof(testId));

        var actor = await FindAuthorizedStaffAsync(actorId, "view test reports");
        var test = await FindRequiredTestWithDetailsAsync(testId);
        test.EnsureCanViewDetails(actor);

        var attempts = await LoadAndSyncTestAttemptsAsync(test);
        var finalized = attempts.Where(a => a.Status != AttemptStatus.InProgress).ToList();
        var totalPoints = test.Questions.Sum(q => q.Points);

        var counts = new TestAttemptCounts(
            attempts.Count,
            attempts.Count(a => a.Status == AttemptStatus.Submitted),
            attempts.Count(a => a.Status == AttemptStatus.AutoSubmitted),
            attempts.Count(a => a.Status == AttemptStatus.InProgress));

        var scoreStats = BuildScoreStats(finalized, totalPoints);
        var questionStats = AggregateQuestionStats(test, finalized);
        var topicAccuracies = BuildTopicAccuracies(test, questionStats, finalized.Count);
        var questionAccuracies = BuildQuestionAccuracies(test, questionStats, finalized.Count);

        return new TeacherTestReport(
            test.Id,
            test.Title,
            test.GetStatus(_clock.UtcNow),
            test.Questions.Count,
            totalPoints,
            counts,
            scoreStats,
            topicAccuracies,
            questionAccuracies);
    }

    private async Task FinalizeIfExpiredOrThrowAsync(TestAttempt attempt, Test test)
    {
        if (attempt.Status != AttemptStatus.InProgress)
            return;

        var deadline = test.Schedule.CalculateEffectiveDeadline(attempt.StartedAtUtc);
        if (_clock.UtcNow > deadline)
        {
            await AutoSubmitAttemptAsync(attempt, test, deadline);
            return;
        }

        throw new ResultNotAvailableException(
            "This attempt is still in progress. Submit it first to view your results.");
    }

    private async Task<IReadOnlyList<TestAttempt>> LoadAndSyncTestAttemptsAsync(Test test)
    {
        var attempts = await _attempts.GetByTestIdAsync(test.Id);
        var now = _clock.UtcNow;

        foreach (var attempt in attempts.Where(a => a.Status == AttemptStatus.InProgress))
        {
            var deadline = test.Schedule.CalculateEffectiveDeadline(attempt.StartedAtUtc);
            if (now > deadline)
                await AutoSubmitAttemptAsync(attempt, test, deadline);
        }

        return attempts;
    }

    private async Task AutoSubmitAttemptAsync(TestAttempt attempt, Test test, DateTime effectiveDeadlineUtc)
    {
        var finalScore = test.CalculateScore(attempt);
        var submittedAtUtc = effectiveDeadlineUtc >= attempt.StartedAtUtc
            ? effectiveDeadlineUtc
            : _clock.UtcNow;

        attempt.AutoSubmit(finalScore, submittedAtUtc);
        await _attempts.UpdateAsync(attempt);

        await _audit.RecordUserActionAsync(
            attempt.StudentId,
            new AuditEvent("ATTEMPT_AUTO_SUBMITTED", nameof(TestAttempt), attempt.Id, $"TestId: {test.Id}, Score: {finalScore}"));
    }

    private async Task<User> FindRequiredActiveUserAsync(Guid userId)
    {
        EnsureNotEmpty(userId, "User ID", nameof(userId));

        var user = await _users.FindByIdAsync(userId)
            ?? throw new UserNotFoundException(userId);

        if (!user.IsActive)
            throw new AccountDeactivatedException();

        return user;
    }

    private async Task<User> FindAuthorizedStudentAsync(Guid studentId, string action)
    {
        var user = await FindRequiredActiveUserAsync(studentId);
        if (user.Role != UserRole.Student)
            throw new UnauthorizedRoleException(user.Role, action);

        return user;
    }

    private async Task<User> FindAuthorizedStaffAsync(Guid actorId, string action)
    {
        var user = await FindRequiredActiveUserAsync(actorId);
        if (user.Role is not (UserRole.Teacher or UserRole.Admin))
            throw new UnauthorizedRoleException(user.Role, action);

        return user;
    }

    private async Task<Test> FindRequiredTestWithDetailsAsync(Guid testId)
    {
        return await _tests.FindByIdWithDetailsAsync(testId)
            ?? throw new TestNotFoundException(testId);
    }

    private static AttemptReviewDetails BuildAttemptReview(Test test, TestAttempt attempt)
    {
        var selectedByQuestion = attempt.Answers.ToDictionary(a => a.QuestionId, a => a.SelectedOptionId);
        var reviews = new List<QuestionResultItem>(test.Questions.Count);
        var statsByQuestion = new Dictionary<Guid, QuestionTallies>();

        foreach (var question in test.Questions.OrderBy(q => q.Id))
        {
            var selectedOptionId = selectedByQuestion.GetValueOrDefault(question.Id);
            var selectedOption = selectedOptionId.HasValue
                ? question.Options.FirstOrDefault(o => o.Id == selectedOptionId.Value)
                : null;
            var correctOption = question.Options.FirstOrDefault(o => o.IsCorrect);

            var outcome = selectedOption switch
            {
                null => AnswerOutcome.Skipped,
                { IsCorrect: true } => AnswerOutcome.Correct,
                _ => AnswerOutcome.Incorrect
            };

            var pointsEarned = outcome == AnswerOutcome.Correct ? question.Points : 0m;
            reviews.Add(new QuestionResultItem(
                question.Id,
                question.Topic?.Name ?? "General",
                question.QuestionText,
                question.Points,
                pointsEarned,
                selectedOption?.OptionText,
                correctOption?.OptionText ?? string.Empty,
                outcome));

            statsByQuestion[question.Id] = new QuestionTallies(
                CorrectCount: outcome == AnswerOutcome.Correct ? 1 : 0,
                SkippedCount: outcome == AnswerOutcome.Skipped ? 1 : 0);
        }

        var topicBreakdown = BuildTopicAccuracies(test, statsByQuestion, finalizedAttemptCount: 1);

        return new AttemptReviewDetails(
            reviews.Count(r => r.Outcome == AnswerOutcome.Correct),
            reviews.Count(r => r.Outcome == AnswerOutcome.Incorrect),
            reviews.Count(r => r.Outcome == AnswerOutcome.Skipped),
            topicBreakdown,
            reviews);
    }

    private static IReadOnlyList<LeaderboardEntry> BuildLeaderboardEntries(
        IReadOnlyList<TestAttempt> attempts,
        decimal totalPoints)
    {
        var finalized = attempts
            .Where(a => a.Status != AttemptStatus.InProgress)
            .OrderByDescending(a => a.Score)
            .ThenBy(a => a.SubmittedAtUtc ?? DateTime.MaxValue)
            .ToList();

        var entries = new List<LeaderboardEntry>(finalized.Count);
        for (var i = 0; i < finalized.Count; i++)
        {
            var current = finalized[i];
            var isTie = i > 0
                && current.Score == finalized[i - 1].Score
                && current.SubmittedAtUtc == finalized[i - 1].SubmittedAtUtc;

            var rank = isTie ? entries[i - 1].Rank : i + 1;
            entries.Add(new LeaderboardEntry(
                rank,
                current.StudentId,
                current.Student?.Name ?? "Unknown Student",
                current.Score,
                totalPoints,
                CalculatePercentage(current.Score, totalPoints),
                current.Status,
                CalculateTimeTaken(current),
                current.SubmittedAtUtc!.Value));
        }

        return entries;
    }

    private static TestScoreStats? BuildScoreStats(
        IReadOnlyList<TestAttempt> finalized,
        decimal totalPoints)
    {
        if (finalized.Count == 0)
            return null;

        var averageScore = Math.Round(finalized.Average(a => a.Score), 2, MidpointRounding.AwayFromZero);
        var averageTicks = (long)finalized.Average(a => CalculateTimeTaken(a).Ticks);

        return new TestScoreStats(
            averageScore,
            CalculatePercentage(averageScore, totalPoints),
            finalized.Max(a => a.Score),
            finalized.Min(a => a.Score),
            TimeSpan.FromTicks(averageTicks));
    }

    private static Dictionary<Guid, QuestionTallies> AggregateQuestionStats(
        Test test,
        IReadOnlyList<TestAttempt> finalized)
    {
        var correctOptionByQuestion = test.Questions
            .ToDictionary(
                q => q.Id,
                q => q.Options.FirstOrDefault(o => o.IsCorrect)?.Id);

        var tallies = test.Questions.ToDictionary(q => q.Id, _ => new QuestionTallies(0, 0));

        foreach (var attempt in finalized)
        {
            var selectedByQuestion = attempt.Answers.ToDictionary(a => a.QuestionId, a => a.SelectedOptionId);
            foreach (var question in test.Questions)
            {
                var current = tallies[question.Id];
                var selectedId = selectedByQuestion.GetValueOrDefault(question.Id);

                if (!selectedId.HasValue)
                    tallies[question.Id] = current with { SkippedCount = current.SkippedCount + 1 };
                else if (correctOptionByQuestion[question.Id] == selectedId.Value)
                    tallies[question.Id] = current with { CorrectCount = current.CorrectCount + 1 };
            }
        }

        return tallies;
    }

    private static IReadOnlyList<TopicAccuracyItem> BuildTopicAccuracies(
        Test test,
        IReadOnlyDictionary<Guid, QuestionTallies> statsByQuestion,
        int finalizedAttemptCount)
    {
        return test.Questions
            .GroupBy(q => q.TopicId)
            .Select(group =>
            {
                var questionCount = group.Count();
                var totalResponses = questionCount * finalizedAttemptCount;
                var correctCount = group.Sum(q => statsByQuestion[q.Id].CorrectCount);
                var skippedCount = group.Sum(q => statsByQuestion[q.Id].SkippedCount);
                var topicName = group.First().Topic?.Name ?? "General";

                return new TopicAccuracyItem(
                    group.Key,
                    topicName,
                    questionCount,
                    totalResponses,
                    correctCount,
                    skippedCount,
                    CalculatePercentage(correctCount, totalResponses));
            })
            .OrderBy(t => t.AccuracyPercentage)
            .ThenBy(t => t.TopicName)
            .ToList();
    }

    private static IReadOnlyList<QuestionAccuracyItem> BuildQuestionAccuracies(
        Test test,
        IReadOnlyDictionary<Guid, QuestionTallies> statsByQuestion,
        int finalizedAttemptCount)
    {
        return test.Questions
            .Select(q =>
            {
                var tally = statsByQuestion[q.Id];
                return new QuestionAccuracyItem(
                    q.Id,
                    q.Topic?.Name ?? "General",
                    q.QuestionText,
                    q.Points,
                    finalizedAttemptCount,
                    tally.CorrectCount,
                    tally.SkippedCount,
                    CalculatePercentage(tally.CorrectCount, finalizedAttemptCount));
            })
            .OrderBy(q => q.AccuracyPercentage)
            .ThenBy(q => q.QuestionText)
            .ToList();
    }

    private static CompletedTestListingItem MapCompletedTestItem(Test test, TestAttempt? attempt)
    {
        var score = attempt is not null && attempt.Status != AttemptStatus.InProgress
            ? attempt.Score
            : (decimal?)null;

        return new CompletedTestListingItem(
            test.Id,
            test.Title,
            test.Schedule.EndTimeUtc,
            test.Questions.Count,
            test.Questions.Sum(q => q.Points),
            attempt?.Status,
            score);
    }

    private static TimeSpan CalculateTimeTaken(TestAttempt attempt)
    {
        var endUtc = attempt.SubmittedAtUtc ?? attempt.StartedAtUtc;
        return endUtc >= attempt.StartedAtUtc ? endUtc - attempt.StartedAtUtc : TimeSpan.Zero;
    }

    private static decimal CalculatePercentage(decimal value, decimal total)
    {
        if (total <= 0m)
            return 0m;

        return Math.Round((value / total) * 100m, 2, MidpointRounding.AwayFromZero);
    }

    private static void EnsureNotEmpty(Guid id, string label, string paramName)
    {
        if (id == Guid.Empty)
            throw new ArgumentException($"{label} cannot be empty.", paramName);
    }

    private readonly record struct QuestionTallies(int CorrectCount, int SkippedCount);
}