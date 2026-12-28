using Quizzer.Core.Enums;

namespace Quizzer.Core.Exceptions;

public sealed class UnauthorizedRoleException : DomainException
{
    public UnauthorizedRoleException(UserRole currentRole, string action)
        : base($"Role '{currentRole}' is not allowed to {action}.")
    {
    }
}