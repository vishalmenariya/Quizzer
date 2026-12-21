using Quizzer.Core.Common;
using Quizzer.Core.Enums;

namespace Quizzer.Core.ValueObjects;

public sealed record UserRegistration
{
    public string Name { get; }
    public string Email { get; }
    public string PasswordHash { get; }
    public UserRole Role { get; }

    public UserRegistration(string name, string email, string passwordHash, UserRole role)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        if (!Enum.IsDefined(role))
            throw new ArgumentOutOfRangeException(nameof(role), "Invalid user role.");

        Name = InputValidator.ValidateName(name);
        Email = InputValidator.ValidateAndNormalizeEmail(email);
        PasswordHash = passwordHash;
        Role = role;
    }
}