using System.Globalization;
using Quizzer.Core.Common;

namespace Quizzer.ConsoleUI.Helpers;

public static class ConsolePrompt
{
    // Selection & confirmation
    public static T? SelectOrCancel<T>(
        IReadOnlyList<T> items,
        string itemLabel,
        Action<T, int> printItem) where T : class
    {
        for (var i = 0; i < items.Count; i++)
            printItem(items[i], i + 1);

        var index = ReadIndexInRange($"{itemLabel} number (0 to cancel)", 0, items.Count);
        return index == 0 ? null : items[index - 1];
    }

    public static bool ConfirmAction(string prompt)
    {
        if (ReadConfirmation(prompt))
            return true;

        ConsoleOutput.PrintInfo("Cancelled.");
        return false;
    }

    public static bool ReadConfirmation(string prompt)
    {
        var raw = ConsoleInput.ReadLine($"{prompt} (y/n)");
        ConsoleInput.ThrowIfCancelled(raw);
        return raw.Equals("y", StringComparison.OrdinalIgnoreCase);
    }

    // Typed parsing
    public static int ReadIndexInRange(string label, int min, int max) =>
        ReadRequiredParsed<int>(
            label,
            (string raw, out int value) => TryParseIntInRange(raw, min, max, out value),
            $"Enter a whole number between {min} and {max}.");

    public static int ReadOptionalIndexInRange(string label, int min, int max, int defaultValue) =>
        ReadOptionalParsed<int>(
            label,
            (string raw, out int value) => TryParseIntInRange(raw, min, max, out value),
            defaultValue,
            $"Enter a whole number between {min} and {max}, press Enter for default, or type {ConsoleInput.CancelCommand}.");

    public static decimal ReadPositiveDecimal(string label) =>
        ReadRequiredParsed<decimal>(label, TryParsePositiveDecimal, "Enter a number greater than 0.");

    public static decimal ReadOptionalPositiveDecimal(string label, decimal defaultValue) =>
        ReadOptionalParsed<decimal>(
            label,
            TryParsePositiveDecimal,
            defaultValue,
            $"Enter a number greater than 0, press Enter to keep current, or type {ConsoleInput.CancelCommand}.");

    public static DateTime ReadLocalDateTimeAsUtc(string label) =>
        ReadRequiredParsed<DateTime>(
            label,
            TryParseLocalDateTime,
            $"Invalid date/time format. Use {ConsoleFormat.DateTimeFormat}.");

    public static DateTime? ReadOptionalLocalDateTimeAsUtc(string label) =>
        ReadOptionalParsed<DateTime?>(
            label,
            TryParseNullableDateTime,
            null,
            $"Invalid date/time format. Use {ConsoleFormat.DateTimeFormat}, press Enter to skip, or type {ConsoleInput.CancelCommand}.");

    private delegate bool TryParser<T>(string input, out T value);

    private static T ReadRequiredParsed<T>(string label, TryParser<T> parser, string errorMessage)
    {
        while (true)
        {
            var raw = ConsoleInput.ReadRequired(label);
            if (parser(raw, out var value))
                return value;

            ConsoleOutput.PrintError(errorMessage);
        }
    }

    private static T ReadOptionalParsed<T>(
        string label,
        TryParser<T> parser,
        T defaultValue,
        string errorMessage)
    {
        while (true)
        {
            var raw = ConsoleInput.ReadLine(label);
            ConsoleInput.ThrowIfCancelled(raw);

            if (string.IsNullOrWhiteSpace(raw))
                return defaultValue;

            if (parser(raw, out var value))
                return value;

            ConsoleOutput.PrintError(errorMessage);
        }
    }

    private static bool TryParseIntInRange(string raw, int min, int max, out int value) =>
        int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
        && value >= min && value <= max;

    private static bool TryParsePositiveDecimal(string raw, out decimal value) =>
        decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out value)
        && value > 0m;

    private static bool TryParseNullableDateTime(string raw, out DateTime? utc)
    {
        if (TryParseLocalDateTime(raw, out var parsed))
        {
            utc = parsed;
            return true;
        }

        utc = null;
        return false;
    }

    private static bool TryParseLocalDateTime(string raw, out DateTime utc)
    {
        if (DateTime.TryParseExact(
                raw,
                ConsoleFormat.DateTimeFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal,
                out var localDateTime))
        {
            utc = localDateTime.ToUniversalTime();
            return true;
        }

        utc = default;
        return false;
    }

    // Validated input
    public static string ReadName(string label = "Full name") =>
        ReadValidated(label, v => InputValidator.ValidateName(v));

    public static string ReadEmail(string label = "Email") =>
        ReadValidated(label, v => InputValidator.ValidateAndNormalizeEmail(v));

    public static string ReadNewPassword(string label = "Password")
    {
        ConsoleOutput.PrintInfo("Password rule: 8-64 chars with uppercase, lowercase, digit, special char, and no spaces.");
        return ReadValidatedPassword(label, v => InputValidator.ValidatePassword(v));
    }

    public static string ReadValidated(string label, Func<string, string> validator) =>
        ReadUntilValid(label, ConsoleInput.ReadRequired, validator);

    public static string ReadValidatedPassword(string label, Func<string, string> validator) =>
        ReadUntilValid(label, ConsoleInput.ReadPassword, validator);

    public static string ReadOptionalValidated(string label, Func<string, string> validator, string defaultValue)
    {
        while (true)
        {
            var raw = ConsoleInput.ReadLine(label);
            ConsoleInput.ThrowIfCancelled(raw);

            if (string.IsNullOrWhiteSpace(raw))
                return defaultValue;

            if (TryValidate(raw, validator, out var valid))
                return valid;
        }
    }

    private static string ReadUntilValid(
        string label,
        Func<string, string> reader,
        Func<string, string> validator)
    {
        while (true)
        {
            if (TryValidate(reader(label), validator, out var valid))
                return valid;
        }
    }

    private static bool TryValidate(string input, Func<string, string> validator, out string valid)
    {
        try
        {
            valid = validator(input);
            return true;
        }
        catch (ArgumentException ex)
        {
            ConsoleOutput.PrintError(ConsoleFormat.StripParameterSuffix(ex.Message));
            valid = string.Empty;
            return false;
        }
    }
}