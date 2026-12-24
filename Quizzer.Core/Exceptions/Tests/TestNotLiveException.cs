namespace Quizzer.Core.Exceptions;

public sealed class TestNotLiveException : DomainException
{
    public TestNotLiveException(Guid testId, string reason)
        : base($"Test '{testId}' cannot be started: {reason}")
    {
    }
}