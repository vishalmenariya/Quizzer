using Quizzer.Core.Entities;

namespace Quizzer.Core.ValueObjects;

public sealed record RescheduleTestRequest
{
    public Guid TestId { get; }
    public TestSchedule NewSchedule { get; }

    public RescheduleTestRequest(Guid testId, TestSchedule newSchedule)
    {
        if (testId == Guid.Empty)
            throw new ArgumentException("Test ID cannot be empty.", nameof(testId));

        ArgumentNullException.ThrowIfNull(newSchedule);

        TestId = testId;
        NewSchedule = newSchedule;
    }
}