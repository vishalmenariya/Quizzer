namespace Quizzer.Core.Exceptions;

public sealed class AiGenerationFailedException : DomainException
{
    public AiGenerationFailedException(string message)
        : base(message)
    {
    }

    public AiGenerationFailedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}