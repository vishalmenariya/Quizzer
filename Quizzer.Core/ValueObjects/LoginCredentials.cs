using Quizzer.Core.Common;

namespace Quizzer.Core.ValueObjects;

public sealed record LoginCredentials
{
    public string Email { get; }
    public string Password { get; }

    public LoginCredentials(string email, string password)
    {
        Email = InputValidator.ValidateAndNormalizeEmail(email);

        ArgumentException.ThrowIfNullOrWhiteSpace(password);
        Password = password;
    }
}