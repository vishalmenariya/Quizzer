using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Services;

internal sealed class AttemptAutoSubmitter
{
    private readonly ITestAttemptRepository _attempts;
    private readonly IAuditService _audit;
    private readonly IClock _clock;

    public AttemptAutoSubmitter(
        ITestAttemptRepository attempts,
        IAuditService audit,
        IClock clock)
    {
        _attempts = attempts;
        _audit = audit;
        _clock = clock;
    }

    public Task<int> SyncExpiredForStudentAsync(IReadOnlyList<TestAttempt> attempts) =>
        SyncExpiredAsync(attempts, a => a.Test);

    public Task<int> SyncExpiredForTestAsync(IReadOnlyList<TestAttempt> attempts, Test test) =>
        SyncExpiredAsync(attempts, _ => test);

    public async Task AutoSubmitAsync(TestAttempt attempt, Test test, DateTime effectiveDeadlineUtc)
    {
        var finalScore = test.CalculateScore(attempt);
        var submittedAtUtc = effectiveDeadlineUtc >= attempt.StartedAtUtc
            ? effectiveDeadlineUtc
            : _clock.UtcNow;

        attempt.AutoSubmit(finalScore, submittedAtUtc);
        await _attempts.UpdateAsync(attempt);

        await _audit.RecordSystemActionAsync(
            new AuditEvent(
                AuditActions.AttemptAutoSubmitted,
                nameof(TestAttempt),
                attempt.Id,
                $"TestId: {test.Id}, StudentId: {attempt.StudentId}, Score: {finalScore}"));
    }

    private async Task<int> SyncExpiredAsync(
        IReadOnlyList<TestAttempt> attempts,
        Func<TestAttempt, Test> testSelector)
    {
        var now = _clock.UtcNow;
        var finalizedCount = 0;

        foreach (var attempt in attempts.Where(a => a.Status == AttemptStatus.InProgress))
        {
            var test = testSelector(attempt);
            var deadline = test.Schedule.CalculateEffectiveDeadline(attempt.StartedAtUtc);
            if (now <= deadline)
                continue;

            await AutoSubmitAsync(attempt, test, deadline);
            finalizedCount++;
        }

        return finalizedCount;
    }
}