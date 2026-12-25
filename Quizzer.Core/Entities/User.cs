using Quizzer.Core.Common;
using Quizzer.Core.Enums;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Entities;

public sealed class User
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public UserRole Role { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    private User()
    {
    }

    public User(UserRegistration registration, DateTime createdAtUtc)
    {
        ArgumentNullException.ThrowIfNull(registration);

        Id = Guid.NewGuid();
        Name = registration.Name;
        Email = registration.Email;
        PasswordHash = registration.PasswordHash;
        Role = registration.Role;
        IsActive = true;
        CreatedAtUtc = createdAtUtc;
    }

    public void UpdateName(string newName)
    {
        Name = InputValidator.ValidateName(newName, nameof(newName));
    }

    public void UpdatePasswordHash(string newPasswordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newPasswordHash);
        PasswordHash = newPasswordHash;
    }

    public void ChangeRole(UserRole newRole)
    {
        if (!Enum.IsDefined(newRole))
            throw new ArgumentOutOfRangeException(nameof(newRole), "Invalid user role.");

        Role = newRole;
    }

    public void Deactivate()
    {
        IsActive = false;
    }

    public void Activate()
    {
        IsActive = true;
    }

    public static string NormalizeEmail(string email)
    {
        return InputValidator.ValidateAndNormalizeEmail(email, nameof(email));
    }
}