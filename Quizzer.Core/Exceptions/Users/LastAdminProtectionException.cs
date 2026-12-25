namespace Quizzer.Core.Exceptions;

public sealed class LastAdminProtectionException : DomainException
{
    public LastAdminProtectionException(string action)
        : base($"Cannot {action} the last active administrator account.")
    {
    }
}