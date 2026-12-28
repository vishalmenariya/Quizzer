using Quizzer.Core.Common;
using Quizzer.Core.Entities;

namespace Quizzer.Core.ValueObjects;

public sealed record RescheduleTestRequest
{
    public Guid TestId { get; }
    public TestSchedule NewSchedule { get; }

    public RescheduleTestRequest(Guid testId, TestSchedule newSchedule)
    {
        Guard.AgainstEmpty(testId, "Test ID", nameof(testId));

        ArgumentNullException.ThrowIfNull(newSchedule);

        TestId = testId;
        NewSchedule = newSchedule;
    }
}