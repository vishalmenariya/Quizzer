using Quizzer.Core.Common;
using Quizzer.Core.Entities;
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
}