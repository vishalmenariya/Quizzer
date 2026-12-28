using Quizzer.Core.Common;

namespace Quizzer.Core.ValueObjects;

public sealed record UpdateTestMetadataRequest
{
    public Guid TestId { get; }
    public TestMetadata Metadata { get; }

    public UpdateTestMetadataRequest(Guid testId, TestMetadata metadata)
    {
        Guard.AgainstEmpty(testId, "Test ID", nameof(testId));

        ArgumentNullException.ThrowIfNull(metadata);

        TestId = testId;
        Metadata = metadata;
    }
}