using Quizzer.Core.Enums;

namespace Quizzer.Core.Exceptions;

public sealed class SelfRegistrationRoleNotAllowedException : DomainException
{
    public SelfRegistrationRoleNotAllowedException(UserRole attemptedRole)
        : base($"Self-registration is only allowed for Student accounts. Role '{attemptedRole}' must be assigned by an administrator.")
    {
    }
}