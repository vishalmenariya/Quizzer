namespace Quizzer.Core.Exceptions;

public sealed class AttemptNotFoundException : DomainException
{
    public AttemptNotFoundException(Guid attemptId)
        : base($"Attempt with ID '{attemptId}' was not found.")
    {
    }
}