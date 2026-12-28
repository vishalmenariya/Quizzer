namespace Quizzer.Core.Exceptions;

public sealed class DuplicateAttemptException : DomainException
{
    public DuplicateAttemptException(Guid testId, Guid studentId)
        : base($"Student '{studentId}' has already attempted test '{testId}'.")
    {
    }
}