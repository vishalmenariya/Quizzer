namespace Quizzer.Core.Exceptions;

public sealed class TestNotAvailableException : DomainException
{
    public TestNotAvailableException(Guid testId, string reason)
        : base($"Test '{testId}' is not available: {reason}")
    {
    }
}