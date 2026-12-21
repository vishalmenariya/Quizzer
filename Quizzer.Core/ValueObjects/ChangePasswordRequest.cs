using Quizzer.Core.Common;

namespace Quizzer.Core.ValueObjects;

public sealed record ChangePasswordRequest
{
    public Guid UserId { get; }
    public string CurrentPassword { get; }
    public string NewPassword { get; }

    public ChangePasswordRequest(Guid userId, string currentPassword, string newPassword)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));

        ArgumentException.ThrowIfNullOrWhiteSpace(currentPassword);

        UserId = userId;
        CurrentPassword = currentPassword;
        NewPassword = InputValidator.ValidatePassword(newPassword, nameof(newPassword));
    }
}