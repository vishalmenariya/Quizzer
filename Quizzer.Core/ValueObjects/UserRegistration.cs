using Quizzer.Core.Entities;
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
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        Name = name.Trim();
        Email = User.NormalizeEmail(email);
        PasswordHash = passwordHash;
        Role = role;
    }
}