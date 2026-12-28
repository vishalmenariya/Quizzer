namespace Quizzer.Core.Exceptions;

public sealed class TestAlreadyStartedException : DomainException
{
    public TestAlreadyStartedException(Guid testId)
        : base($"Test '{testId}' has already started and can no longer be modified.")
    {
    }
}