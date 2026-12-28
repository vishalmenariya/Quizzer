using System.Text.RegularExpressions;

namespace Quizzer.Core.Common;

public static partial class InputValidator
{
    private const int MaxEmailLength = 254;
    private const int MaxDescriptionLength = 500;
    private const int RegexTimeoutMs = 100;

    [GeneratedRegex(@"^[\p{L}][\p{L} .'-]{1,99}$", RegexOptions.None, RegexTimeoutMs)]
    private static partial Regex NameRegex();

    [GeneratedRegex(@"^[A-Za-z0-9_%+-]+(?:\.[A-Za-z0-9_%+-]+)*@(?:[A-Za-z0-9](?:[A-Za-z0-9-]*[A-Za-z0-9])?\.)+[A-Za-z]{2,}$", RegexOptions.None, RegexTimeoutMs)]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z0-9\s])\S{8,64}$", RegexOptions.None, RegexTimeoutMs)]
    private static partial Regex PasswordRegex();

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9 .,'"":;&()/+#-]{2,119}$", RegexOptions.None, RegexTimeoutMs)]
    private static partial Regex TestTitleRegex();

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9 .+#/-]{1,49}$", RegexOptions.None, RegexTimeoutMs)]
    private static partial Regex TopicNameRegex();

    public static string ValidateName(string name, string paramName = "name") =>
        ValidateTrimmedPattern(
            name,
            NameRegex(),
            "Name must be 2-100 characters and contain only letters, spaces, hyphens, apostrophes, or periods.",
            paramName);

    public static string ValidateTestTitle(string title, string paramName = "title") =>
        ValidateTrimmedPattern(
            title,
            TestTitleRegex(),
            "Test title must be 3-120 characters and start with a letter or number.",
            paramName);

    public static string ValidateTopicName(string name, string paramName = "name") =>
        ValidateTrimmedPattern(
            name,
            TopicNameRegex(),
            "Topic name must be 2-50 characters and start with a letter or number.",
            paramName);

    private static string ValidateTrimmedPattern(string value, Regex regex, string errorMessage, string paramName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);

        var trimmed = value.Trim();
        if (!regex.IsMatch(trimmed))
            throw new ArgumentException(errorMessage, paramName);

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

    public static string ValidateTestDescription(string? description, string paramName = "description") =>
        ValidateOptionalText(description, MaxDescriptionLength, "Description", paramName);

    public static string ValidateOptionalText(string? value, int maxLength, string label, string paramName)
    {
        var trimmed = (value ?? string.Empty).Trim();
        if (trimmed.Length > maxLength)
            throw new ArgumentException($"{label} cannot exceed {maxLength} characters.", paramName);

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