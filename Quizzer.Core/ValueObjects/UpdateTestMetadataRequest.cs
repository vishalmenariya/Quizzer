namespace Quizzer.Core.ValueObjects;

public sealed record UpdateTestMetadataRequest
{
    public Guid TestId { get; }
    public Guid ActorId { get; }
    public TestMetadata Metadata { get; }

    public UpdateTestMetadataRequest(Guid testId, Guid actorId, TestMetadata metadata)
    {
        if (testId == Guid.Empty)
            throw new ArgumentException("Test ID cannot be empty.", nameof(testId));

        if (actorId == Guid.Empty)
            throw new ArgumentException("Actor ID cannot be empty.", nameof(actorId));

        ArgumentNullException.ThrowIfNull(metadata);

        TestId = testId;
        ActorId = actorId;
        Metadata = metadata;
    }
}