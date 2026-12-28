using Quizzer.Core.Common;
using Quizzer.Core.Enums;

namespace Quizzer.Core.ValueObjects;

public sealed record RegisterUserRequest
{
    public string Name { get; }
    public string Email { get; }
    public string Password { get; }
    public UserRole Role { get; }

    public RegisterUserRequest(string name, string email, string password, UserRole role)
    {
        Guard.AgainstInvalidEnum(role, "Invalid user role.", nameof(role));

        Name = InputValidator.ValidateName(name);
        Email = InputValidator.ValidateAndNormalizeEmail(email);
        Password = InputValidator.ValidatePassword(password);
        Role = role;
    }
}