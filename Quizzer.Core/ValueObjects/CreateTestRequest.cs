using Quizzer.Core.Entities;

namespace Quizzer.Core.ValueObjects;

public sealed record CreateTestRequest
{
    public TestMetadata Metadata { get; }
    public TestSchedule Schedule { get; }

    public CreateTestRequest(TestMetadata metadata, TestSchedule schedule)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(schedule);

        Metadata = metadata;
        Schedule = schedule;
    }
}