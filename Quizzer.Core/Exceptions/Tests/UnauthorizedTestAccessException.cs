namespace Quizzer.Core.Exceptions;

public sealed class UnauthorizedTestAccessException : DomainException
{
    public UnauthorizedTestAccessException(Guid userId, Guid testId)
        : base($"User '{userId}' is not authorized to modify test '{testId}'.")
    {
    }
}