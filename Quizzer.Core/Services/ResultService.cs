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
        Guard.AgainstEmpty(attemptId, "Attempt ID", nameof(attemptId));

        var attempt = await _attempts.FindByIdWithAnswersAsync(attemptId)
            ?? throw new AttemptNotFoundException(attemptId);

        attempt.EnsureOwnedBy(student.Id);
        var test = await ServiceGuards.FindRequiredTestWithDetailsAsync(_tests, attempt.TestId);

        await FinalizeIfExpiredOrThrowAsync(attempt, test);

        var summary = ResultAnalytics.BuildAttemptSummary(attempt, test);
        var areAnswersRevealed = test.Schedule.HasEnded(_clock.UtcNow);
        var review = areAnswersRevealed ? ResultAnalytics.BuildAttemptReview(test, attempt) : null;

        return new AttemptResultView(
            summary,
            ResultAnalytics.CalculatePercentage(attempt.Score, summary.TotalPoints),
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
        await _autoSubmitter.SyncExpiredForStudentAsync(attempts);

        var attemptByTestId = attempts.ToDictionary(attempt => attempt.TestId);

        return tests
            .Where(test => test.Schedule.HasEnded(now))
            .OrderByDescending(test => test.Schedule.EndTimeUtc)
            .Select(test => MapCompletedTestItem(test, attemptByTestId.GetValueOrDefault(test.Id)))
            .ToList();
    }

    public async Task<LeaderboardView> GetLeaderboardAsync(Guid actorId, Guid testId)
    {
        Guard.AgainstEmpty(testId, "Test ID", nameof(testId));

        var actor = await ServiceGuards.FindActiveUserAsync(_users, actorId, "Actor ID", nameof(actorId));
        var test = await ServiceGuards.FindRequiredTestWithDetailsAsync(_tests, testId);
        var now = _clock.UtcNow;

        test.EnsureCanViewLeaderboard(actor, now);

        var attempts = await LoadAndSyncTestAttemptsAsync(test);
        var totalPoints = test.GetTotalPoints();
        var entries = ResultAnalytics.BuildLeaderboardEntries(attempts, totalPoints);

        return new LeaderboardView(test.Id, test.Title, test.GetStatus(now), totalPoints, entries);
    }

    public async Task<TeacherTestReport> GetTeacherTestReportAsync(Guid actorId, Guid testId)
    {
        Guard.AgainstEmpty(testId, "Test ID", nameof(testId));

        var actor = await ServiceGuards.FindAuthorizedStaffAsync(_users, actorId, "view test reports");
        var test = await ServiceGuards.FindRequiredTestWithDetailsAsync(_tests, testId);
        test.EnsureCanViewDetails(actor);

        var attempts = await LoadAndSyncTestAttemptsAsync(test);
        var finalizedAttempts = attempts.Where(attempt => attempt.Status != AttemptStatus.InProgress).ToList();
        var totalPoints = test.GetTotalPoints();

        var counts = new TestAttemptCounts(
            attempts.Count,
            attempts.Count(attempt => attempt.Status == AttemptStatus.Submitted),
            attempts.Count(attempt => attempt.Status == AttemptStatus.AutoSubmitted),
            attempts.Count(attempt => attempt.Status == AttemptStatus.InProgress));

        var scoreStats = ResultAnalytics.BuildScoreStats(finalizedAttempts, totalPoints);
        var questionTallies = ResultAnalytics.AggregateQuestionStats(test, finalizedAttempts);
        var topicAccuracies = ResultAnalytics.BuildTopicAccuracies(test, questionTallies, finalizedAttempts.Count);
        var questionAccuracies = ResultAnalytics.BuildQuestionAccuracies(test, questionTallies, finalizedAttempts.Count);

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

        var effectiveDeadlineUtc = test.Schedule.CalculateEffectiveDeadline(attempt.StartedAtUtc);
        if (_clock.UtcNow > effectiveDeadlineUtc)
        {
            await _autoSubmitter.AutoSubmitAsync(attempt, test, effectiveDeadlineUtc);
            return;
        }

        throw new ResultNotAvailableException(
            "This attempt is still in progress. Submit it first to view your results.");
    }

    private async Task<IReadOnlyList<TestAttempt>> LoadAndSyncTestAttemptsAsync(Test test)
    {
        var attempts = await _attempts.GetByTestIdAsync(test.Id);
        await _autoSubmitter.SyncExpiredForTestAsync(attempts, test);
        return attempts;
    }

    private static CompletedTestListingItem MapCompletedTestItem(Test test, TestAttempt? attempt)
    {
        var studentScore = attempt is not null && attempt.Status != AttemptStatus.InProgress
            ? attempt.Score
            : (decimal?)null;

        return new CompletedTestListingItem(
            test.Id,
            test.Title,
            test.Schedule.EndTimeUtc,
            test.Questions.Count,
            test.GetTotalPoints(),
            attempt?.Status,
            studentScore);
    }
}