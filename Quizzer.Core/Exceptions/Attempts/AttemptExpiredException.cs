namespace Quizzer.Core.Exceptions;

public sealed class AttemptExpiredException : DomainException
{
    public AttemptExpiredException(Guid attemptId)
        : base($"Time expired for attempt '{attemptId}'. Your previously saved answers have been automatically submitted.")
    {
    }
}