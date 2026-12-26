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
    private readonly IClock _clock;
    private readonly AttemptAutoSubmitter _autoSubmitter;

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
        _clock = clock;
        _autoSubmitter = new AttemptAutoSubmitter(attempts, audit, clock);
    }

    public async Task<AttemptResultView> GetStudentAttemptResultAsync(Guid studentId, Guid attemptId)
    {
        var student = await ServiceGuards.FindAuthorizedStudentAsync(_users, studentId, "view attempt results");
        ServiceGuards.EnsureNotEmpty(attemptId, "Attempt ID", nameof(attemptId));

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
        var review = areAnswersRevealed ? ResultAnalytics.BuildAttemptReview(test, attempt) : null;

        return new AttemptResultView(
            summary,
            ResultAnalytics.CalculatePercentage(attempt.Score, totalPoints),
            ResultAnalytics.CalculateTimeTaken(attempt),
            areAnswersRevealed,
            test.Schedule.EndTimeUtc,
            review);
    }

    public async Task<IReadOnlyList<CompletedTestListingItem>> GetCompletedTestsForLeaderboardAsync(Guid studentId)
    {
        var student = await ServiceGuards.FindAuthorizedStudentAsync(_users, studentId, "view completed tests");
        var tests = await _tests.GetAvailableForStudentsAsync();
        var attempts = await _attempts.GetByStudentIdAsync(student.Id);

        var now = _clock.UtcNow;
        foreach (var attempt in attempts.Where(a => a.Status == AttemptStatus.InProgress))
        {
            var deadline = attempt.Test.Schedule.CalculateEffectiveDeadline(attempt.StartedAtUtc);
            if (now > deadline)
                await _autoSubmitter.AutoSubmitAsync(attempt, attempt.Test, deadline);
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
        ServiceGuards.EnsureNotEmpty(testId, "Test ID", nameof(testId));

        var actor = await ServiceGuards.FindActiveUserAsync(_users, actorId, "Actor ID", nameof(actorId));
        var test = await FindRequiredTestWithDetailsAsync(testId);
        var now = _clock.UtcNow;

        test.EnsureCanViewLeaderboard(actor, now);

        var attempts = await LoadAndSyncTestAttemptsAsync(test);
        var totalPoints = test.Questions.Sum(q => q.Points);
        var entries = ResultAnalytics.BuildLeaderboardEntries(attempts, totalPoints);

        return new LeaderboardView(test.Id, test.Title, test.GetStatus(now), totalPoints, entries);
    }

    public async Task<TeacherTestReport> GetTeacherTestReportAsync(Guid actorId, Guid testId)
    {
        ServiceGuards.EnsureNotEmpty(testId, "Test ID", nameof(testId));

        var actor = await ServiceGuards.FindAuthorizedStaffAsync(_users, actorId, "view test reports");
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

        var scoreStats = ResultAnalytics.BuildScoreStats(finalized, totalPoints);
        var questionStats = ResultAnalytics.AggregateQuestionStats(test, finalized);
        var topicAccuracies = ResultAnalytics.BuildTopicAccuracies(test, questionStats, finalized.Count);
        var questionAccuracies = ResultAnalytics.BuildQuestionAccuracies(test, questionStats, finalized.Count);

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
            await _autoSubmitter.AutoSubmitAsync(attempt, test, deadline);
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
                await _autoSubmitter.AutoSubmitAsync(attempt, test, deadline);
        }

        return attempts;
    }

    private async Task<Test> FindRequiredTestWithDetailsAsync(Guid testId)
    {
        return await _tests.FindByIdWithDetailsAsync(testId)
            ?? throw new TestNotFoundException(testId);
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
}