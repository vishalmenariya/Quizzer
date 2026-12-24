namespace Quizzer.Core.Exceptions;

public sealed class InvalidOptionException : DomainException
{
    public InvalidOptionException(Guid optionId, Guid questionId)
        : base($"Option '{optionId}' does not belong to question '{questionId}'.")
    {
    }
}