using Quizzer.Core.Entities;

namespace Quizzer.Core.ValueObjects;

public sealed record RescheduleTestRequest
{
    public Guid TestId { get; }
    public Guid ActorId { get; }
    public TestSchedule NewSchedule { get; }

    public RescheduleTestRequest(Guid testId, Guid actorId, TestSchedule newSchedule)
    {
        if (testId == Guid.Empty)
            throw new ArgumentException("Test ID cannot be empty.", nameof(testId));

        if (actorId == Guid.Empty)
            throw new ArgumentException("Actor ID cannot be empty.", nameof(actorId));

        ArgumentNullException.ThrowIfNull(newSchedule);

        TestId = testId;
        ActorId = actorId;
        NewSchedule = newSchedule;
    }
}