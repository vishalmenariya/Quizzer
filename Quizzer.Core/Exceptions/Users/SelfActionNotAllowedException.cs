namespace Quizzer.Core.Exceptions;

public sealed class SelfActionNotAllowedException : DomainException
{
    public SelfActionNotAllowedException(string action)
        : base($"You cannot {action} your own account.")
    {
    }
}