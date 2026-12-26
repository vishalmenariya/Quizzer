using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;

namespace Quizzer.Tests.Domain;

public sealed class TestAttemptTests
{
    private static readonly DateTime StartUtc = new(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void EnsureOwnedBy_DifferentStudent_ThrowsUnauthorizedAttemptAccessException()
    {
        var attempt = new TestAttempt(Guid.NewGuid(), Guid.NewGuid(), StartUtc);

        Assert.Throws<UnauthorizedAttemptAccessException>(() =>
            attempt.EnsureOwnedBy(Guid.NewGuid()));
    }

    [Fact]
    public void SaveOrUpdateAnswer_CreateUpdateAndClear_MaintainsSingleAnswerRow()
    {
        var attempt = new TestAttempt(Guid.NewGuid(), Guid.NewGuid(), StartUtc);
        var questionId = Guid.NewGuid();
        var optionA = Guid.NewGuid();
        var optionB = Guid.NewGuid();

        attempt.SaveOrUpdateAnswer(questionId, optionA, StartUtc.AddMinutes(1));
        attempt.SaveOrUpdateAnswer(questionId, optionB, StartUtc.AddMinutes(2));
        Assert.Equal(optionB, Assert.Single(attempt.Answers).SelectedOptionId);

        attempt.SaveOrUpdateAnswer(questionId, null, StartUtc.AddMinutes(3));
        Assert.Null(Assert.Single(attempt.Answers).SelectedOptionId);
    }

    [Fact]
    public void SubmitManually_NegativeScore_ThrowsArgumentOutOfRangeException()
    {
        var attempt = new TestAttempt(Guid.NewGuid(), Guid.NewGuid(), StartUtc);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            attempt.SubmitManually(-1m, StartUtc.AddMinutes(5)));
    }

    [Fact]
    public void SubmitManually_BeforeStartTime_ThrowsArgumentException()
    {
        var attempt = new TestAttempt(Guid.NewGuid(), Guid.NewGuid(), StartUtc);

        Assert.Throws<ArgumentException>(() =>
            attempt.SubmitManually(1m, StartUtc.AddMinutes(-1)));
    }

    [Fact]
    public void AutoSubmit_AfterAlreadySubmitted_ThrowsAttemptAlreadyFinalizedException()
    {
        var attempt = new TestAttempt(Guid.NewGuid(), Guid.NewGuid(), StartUtc);
        attempt.SubmitManually(2m, StartUtc.AddMinutes(5));

        Assert.Throws<AttemptAlreadyFinalizedException>(() =>
            attempt.AutoSubmit(2m, StartUtc.AddMinutes(6)));
    }

    [Fact]
    public void SaveOrUpdateAnswer_AfterFinalized_ThrowsAttemptAlreadyFinalizedException()
    {
        var attempt = new TestAttempt(Guid.NewGuid(), Guid.NewGuid(), StartUtc);
        attempt.SubmitManually(1m, StartUtc.AddMinutes(5));

        Assert.Throws<AttemptAlreadyFinalizedException>(() =>
            attempt.SaveOrUpdateAnswer(Guid.NewGuid(), Guid.NewGuid(), StartUtc.AddMinutes(6)));
        Assert.Equal(AttemptStatus.Submitted, attempt.Status);
    }
}