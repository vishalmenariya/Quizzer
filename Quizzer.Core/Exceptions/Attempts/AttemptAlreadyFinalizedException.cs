namespace Quizzer.Core.Exceptions;

public sealed class AttemptAlreadyFinalizedException : DomainException
{
    public AttemptAlreadyFinalizedException(Guid attemptId)
        : base($"Attempt '{attemptId}' has already been finalized.")
    {
    }
}