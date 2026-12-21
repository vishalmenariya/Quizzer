namespace Quizzer.Core.Exceptions;

public sealed class InvalidTestScheduleException : DomainException
{
    public InvalidTestScheduleException(string message) : base(message)
    {
    }
}