using Quizzer.Core.Entities;

namespace Quizzer.Core.ValueObjects;

public sealed record CreateTestRequest
{
    public Guid TeacherId { get; }
    public TestMetadata Metadata { get; }
    public TestSchedule Schedule { get; }

    public CreateTestRequest(Guid teacherId, TestMetadata metadata, TestSchedule schedule)
    {
        if (teacherId == Guid.Empty)
            throw new ArgumentException("Teacher ID cannot be empty.", nameof(teacherId));

        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(schedule);

        TeacherId = teacherId;
        Metadata = metadata;
        Schedule = schedule;
    }
}