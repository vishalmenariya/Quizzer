namespace Quizzer.Core.Exceptions;

public sealed class TestNotFoundException : DomainException
{
    public TestNotFoundException(Guid testId)
        : base($"Test with ID '{testId}' was not found.")
    {
    }
}