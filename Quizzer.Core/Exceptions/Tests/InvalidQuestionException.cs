namespace Quizzer.Core.Exceptions;

public sealed class InvalidQuestionException : DomainException
{
    public InvalidQuestionException(string message) : base(message)
    {
    }
}