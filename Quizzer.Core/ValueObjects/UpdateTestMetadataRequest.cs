namespace Quizzer.Core.ValueObjects;

public sealed record UpdateTestMetadataRequest
{
    public Guid TestId { get; }
    public TestMetadata Metadata { get; }

    public UpdateTestMetadataRequest(Guid testId, TestMetadata metadata)
    {
        if (testId == Guid.Empty)
            throw new ArgumentException("Test ID cannot be empty.", nameof(testId));

        ArgumentNullException.ThrowIfNull(metadata);

        TestId = testId;
        Metadata = metadata;
    }
}