namespace Quizzer.Core.Exceptions;

public sealed class ResultNotAvailableException : DomainException
{
    public ResultNotAvailableException(string message)
        : base(message)
    {
    }
}