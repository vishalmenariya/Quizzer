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

        var selectedNumber = ReadIndexInRange($"{itemLabel} number (0 to cancel)", 0, items.Count);
        return selectedNumber == 0 ? null : items[selectedNumber - 1];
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
        var confirmationInput = ConsoleInput.ReadLine($"{prompt} (y/n)");
        ConsoleInput.ThrowIfCancelled(confirmationInput);
        return confirmationInput.Equals("y", StringComparison.OrdinalIgnoreCase);
    }

    // Typed parsing
    public static int ReadIndexInRange(string label, int min, int max) =>
        ReadRequiredParsed<int>(
            label,
            (string candidateInput, out int parsedValue) => TryParseIntInRange(candidateInput, min, max, out parsedValue),
            $"Enter a whole number between {min} and {max}.");

    public static int ReadOptionalIndexInRange(string label, int min, int max, int defaultValue) =>
        ReadOptionalParsed<int>(
            label,
            (string candidateInput, out int parsedValue) => TryParseIntInRange(candidateInput, min, max, out parsedValue),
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

    private delegate bool TryParser<T>(string input, out T parsedValue);

    private static T ReadRequiredParsed<T>(string label, TryParser<T> parser, string errorMessage)
    {
        while (true)
        {
            var userInput = ConsoleInput.ReadRequired(label);
            if (parser(userInput, out var parsedValue))
                return parsedValue;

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
            var userInput = ConsoleInput.ReadLine(label);
            ConsoleInput.ThrowIfCancelled(userInput);

            if (string.IsNullOrWhiteSpace(userInput))
                return defaultValue;

            if (parser(userInput, out var parsedValue))
                return parsedValue;

            ConsoleOutput.PrintError(errorMessage);
        }
    }

    private static bool TryParseIntInRange(string input, int min, int max, out int parsedValue) =>
        int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsedValue)
        && parsedValue >= min && parsedValue <= max;

    private static bool TryParsePositiveDecimal(string input, out decimal parsedValue) =>
        decimal.TryParse(input, NumberStyles.Number, CultureInfo.InvariantCulture, out parsedValue)
        && parsedValue > 0m;

    private static bool TryParseNullableDateTime(string input, out DateTime? utcDateTime)
    {
        if (TryParseLocalDateTime(input, out var parsedUtc))
        {
            utcDateTime = parsedUtc;
            return true;
        }

        utcDateTime = null;
        return false;
    }

    private static bool TryParseLocalDateTime(string input, out DateTime utcDateTime)
    {
        if (DateTime.TryParseExact(
                input,
                ConsoleFormat.DateTimeFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal,
                out var localDateTime))
        {
            utcDateTime = localDateTime.ToUniversalTime();
            return true;
        }

        utcDateTime = default;
        return false;
    }

    // Validated input
    public static string ReadName(string label = "Full name") =>
        ReadValidated(label, candidateName => InputValidator.ValidateName(candidateName));

    public static string ReadEmail(string label = "Email") =>
        ReadValidated(label, candidateEmail => InputValidator.ValidateAndNormalizeEmail(candidateEmail));

    public static string ReadNewPassword(string label = "Password")
    {
        ConsoleOutput.PrintInfo("Password rule: 8-64 chars with uppercase, lowercase, digit, special char, and no spaces.");
        return ReadValidatedPassword(label, candidatePassword => InputValidator.ValidatePassword(candidatePassword));
    }

    public static string ReadValidated(string label, Func<string, string> validator) =>
        ReadUntilValid(label, ConsoleInput.ReadRequired, validator);

    public static string ReadValidatedPassword(string label, Func<string, string> validator) =>
        ReadUntilValid(label, ConsoleInput.ReadPassword, validator);

    public static string ReadOptionalValidated(string label, Func<string, string> validator, string defaultValue)
    {
        while (true)
        {
            var userInput = ConsoleInput.ReadLine(label);
            ConsoleInput.ThrowIfCancelled(userInput);

            if (string.IsNullOrWhiteSpace(userInput))
                return defaultValue;

            if (TryValidate(userInput, validator, out var validatedText))
                return validatedText;
        }
    }

    private static string ReadUntilValid(
        string label,
        Func<string, string> reader,
        Func<string, string> validator)
    {
        while (true)
        {
            if (TryValidate(reader(label), validator, out var validatedText))
                return validatedText;
        }
    }

    private static bool TryValidate(string input, Func<string, string> validator, out string validatedText)
    {
        try
        {
            validatedText = validator(input);
            return true;
        }
        catch (ArgumentException ex)
        {
            ConsoleOutput.PrintError(ConsoleFormat.StripParameterSuffix(ex.Message));
            validatedText = string.Empty;
            return false;
        }
    }
}