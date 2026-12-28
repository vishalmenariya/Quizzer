using Quizzer.Core.Common;

namespace Quizzer.Core.ValueObjects;

public sealed record ChangePasswordRequest
{
    public string CurrentPassword { get; }
    public string NewPassword { get; }

    public ChangePasswordRequest(string currentPassword, string newPassword)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(currentPassword);

        CurrentPassword = currentPassword;
        NewPassword = InputValidator.ValidatePassword(newPassword, nameof(newPassword));
    }
}