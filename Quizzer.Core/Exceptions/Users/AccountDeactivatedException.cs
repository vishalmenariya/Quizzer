namespace Quizzer.Core.Exceptions;

public sealed class AccountDeactivatedException : DomainException
{
    public AccountDeactivatedException()
        : base("This account has been deactivated. Contact an administrator.")
    {
    }
}