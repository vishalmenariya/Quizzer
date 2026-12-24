namespace Quizzer.Core.Exceptions;

public sealed class UnauthorizedAttemptAccessException : DomainException
{
    public UnauthorizedAttemptAccessException(Guid studentId, Guid attemptId)
        : base($"Student '{studentId}' is not authorized to access attempt '{attemptId}'.")
    {
    }
}