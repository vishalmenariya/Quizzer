using System.Text.RegularExpressions;

namespace Quizzer.Core.Common;

public static partial class InputValidator
{
    private const int MaxEmailLength = 254;
    private const int MaxDescriptionLength = 500;
    private const int RegexTimeoutMs = 100;

    // 2–100 chars: starts with a Unicode letter; allows letters, spaces, '.', '\'', '-'
    [GeneratedRegex(@"^[\p{L}][\p{L} .'-]{1,99}$", RegexOptions.None, RegexTimeoutMs)]
    private static partial Regex NameRegex();

    // Standard local@domain.tld without leading/trailing hyphens or double dots; supports .local
    [GeneratedRegex(@"^[A-Za-z0-9_%+-]+(?:\.[A-Za-z0-9_%+-]+)*@(?:[A-Za-z0-9](?:[A-Za-z0-9-]*[A-Za-z0-9])?\.)+[A-Za-z]{2,}$", RegexOptions.None, RegexTimeoutMs)]
    private static partial Regex EmailRegex();

    // 8–64 chars: at least 1 lower, 1 upper, 1 digit, 1 special char, and no whitespace
    [GeneratedRegex(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z0-9\s])\S{8,64}$", RegexOptions.None, RegexTimeoutMs)]
    private static partial Regex PasswordRegex();

    // 3–120 chars: starts with alphanumeric; allows common title punctuation (C#, .NET, :, ())
    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9 .,'"":;&()/+#-]{2,119}$", RegexOptions.None, RegexTimeoutMs)]
    private static partial Regex TestTitleRegex();

    // 2–50 chars: starts with alphanumeric; allows C#, C++, CI/CD, ASP.NET Core
    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9 .+#/-]{1,49}$", RegexOptions.None, RegexTimeoutMs)]
    private static partial Regex TopicNameRegex();

    public static string ValidateName(string name, string paramName = "name")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name, paramName);

        var trimmed = name.Trim();
        if (!NameRegex().IsMatch(trimmed))
            throw new ArgumentException("Name must be 2-100 characters and contain only letters, spaces, hyphens, apostrophes, or periods.", paramName);

        return trimmed;
    }

    public static string ValidateAndNormalizeEmail(string email, string paramName = "email")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email, paramName);

        var trimmed = email.Trim();
        if (trimmed.Length > MaxEmailLength || !EmailRegex().IsMatch(trimmed))
            throw new ArgumentException("Email address format is invalid.", paramName);

        return trimmed.ToLowerInvariant();
    }

    public static string ValidatePassword(string password, string paramName = "password")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password, paramName);

        if (!PasswordRegex().IsMatch(password))
            throw new ArgumentException("Password must be 8-64 characters with uppercase, lowercase, digit, special character, and no spaces.", paramName);

        return password;
    }

    public static string ValidateTestTitle(string title, string paramName = "title")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title, paramName);

        var trimmed = title.Trim();
        if (!TestTitleRegex().IsMatch(trimmed))
            throw new ArgumentException("Test title must be 3-120 characters and start with a letter or number.", paramName);

        return trimmed;
    }

    public static string ValidateTestDescription(string? description, string paramName = "description")
    {
        var trimmed = (description ?? string.Empty).Trim();
        if (trimmed.Length > MaxDescriptionLength)
            throw new ArgumentException($"Description cannot exceed {MaxDescriptionLength} characters.", paramName);

        return trimmed;
    }

    public static string ValidateTopicName(string name, string paramName = "name")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name, paramName);

        var trimmed = name.Trim();
        if (!TopicNameRegex().IsMatch(trimmed))
            throw new ArgumentException("Topic name must be 2-50 characters and start with a letter or number.", paramName);

        return trimmed;
    }

    public static string ValidateRequiredText(string value, int maxLength, string paramName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
            throw new ArgumentException($"{paramName} cannot exceed {maxLength} characters.", paramName);

        return trimmed;
    }
}