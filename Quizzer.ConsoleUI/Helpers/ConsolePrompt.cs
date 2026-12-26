using System.Globalization;
using System.Text;
using Quizzer.Core.Common;

namespace Quizzer.ConsoleUI.Helpers;

public static class ConsolePrompt
{
    public const string CancelCommand = "/cancel";
    public const string DateTimeFormat = "yyyy-MM-dd HH:mm";
    public const string DateTimeWithSecondsFormat = "yyyy-MM-dd HH:mm:ss";

    public static void PrintHeader(string title)
    {
        Console.WriteLine();
        Console.WriteLine($"=== {title} ===");
    }

    public static void PrintSuccess(string message) => PrintColored(message, ConsoleColor.Green);

    public static void PrintError(string message) => PrintColored(message, ConsoleColor.Red);

    public static void PrintInfo(string message) => PrintColored(message, ConsoleColor.Cyan);

    public static void PrintCancelHint() => PrintInfo($"Type {CancelCommand} at any prompt to cancel.");

    public static bool IsCancelCommand(string input) =>
        string.Equals(input.Trim(), CancelCommand, StringComparison.OrdinalIgnoreCase);

    public static void ThrowIfCancelled(string input)
    {
        if (IsCancelCommand(input))
            throw new InputCancelledException();
    }

    public static string ReadLine(string label)
    {
        Console.Write($"{label}: ");
        return (Console.ReadLine() ?? string.Empty).Trim();
    }

    public static string ReadRequired(string label)
    {
        while (true)
        {
            var value = ReadLine(label);
            ThrowIfCancelled(value);

            if (!string.IsNullOrWhiteSpace(value))
                return value;

            PrintError($"{label} cannot be empty.");
        }
    }

    public static string? ReadOptionalTrimmed(string label)
    {
        var raw = ReadLine(label);
        ThrowIfCancelled(raw);
        return string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
    }

    public static bool ReadConfirmation(string prompt)
    {
        var raw = ReadLine($"{prompt} (y/n)");
        ThrowIfCancelled(raw);
        return raw.Equals("y", StringComparison.OrdinalIgnoreCase);
    }

    public static int ReadIndexInRange(string label, int min, int max)
    {
        while (true)
        {
            var raw = ReadRequired(label);
            if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                && value >= min && value <= max)
            {
                return value;
            }

            PrintError($"Enter a whole number between {min} and {max}.");
        }
    }

    public static int ReadOptionalIndexInRange(string label, int min, int max, int defaultValue)
    {
        while (true)
        {
            var raw = ReadLine(label);
            ThrowIfCancelled(raw);

            if (string.IsNullOrWhiteSpace(raw))
                return defaultValue;

            if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                && value >= min && value <= max)
            {
                return value;
            }

            PrintError($"Enter a whole number between {min} and {max}, press Enter for default, or type {CancelCommand}.");
        }
    }

    public static decimal ReadPositiveDecimal(string label)
    {
        while (true)
        {
            var raw = ReadRequired(label);
            if (decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) && value > 0)
                return value;

            PrintError("Enter a number greater than 0.");
        }
    }

    public static decimal ReadOptionalPositiveDecimal(string label, decimal defaultValue)
    {
        while (true)
        {
            var raw = ReadLine(label);
            ThrowIfCancelled(raw);

            if (string.IsNullOrWhiteSpace(raw))
                return defaultValue;

            if (decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) && value > 0)
                return value;

            PrintError($"Enter a number greater than 0, press Enter to keep current, or type {CancelCommand}.");
        }
    }

    public static DateTime ReadLocalDateTimeAsUtc(string label)
    {
        while (true)
        {
            var raw = ReadRequired(label);
            if (TryParseLocalDateTime(raw, out var utc))
                return utc;

            PrintError($"Invalid date/time format. Use {DateTimeFormat}.");
        }
    }

    public static DateTime? ReadOptionalLocalDateTimeAsUtc(string label)
    {
        while (true)
        {
            var raw = ReadLine(label);
            ThrowIfCancelled(raw);

            if (string.IsNullOrWhiteSpace(raw))
                return null;

            if (TryParseLocalDateTime(raw, out var utc))
                return utc;

            PrintError($"Invalid date/time format. Use {DateTimeFormat}, press Enter to skip, or type {CancelCommand}.");
        }
    }

    public static string ReadPassword(string label)
    {
        while (true)
        {
            Console.Write($"{label}: ");
            var password = CaptureMaskedInput();
            ThrowIfCancelled(password);

            if (!string.IsNullOrWhiteSpace(password))
                return password;

            PrintError("Password cannot be empty.");
        }
    }

    public static string ReadValidated(string label, Func<string, string> validator)
    {
        return ReadUntilValid(label, ReadRequired, validator);
    }

    public static string ReadOptionalValidated(string label, Func<string, string> validator, string defaultValue)
    {
        while (true)
        {
            var raw = ReadLine(label);
            ThrowIfCancelled(raw);

            if (string.IsNullOrWhiteSpace(raw))
                return defaultValue;

            try
            {
                return validator(raw);
            }
            catch (ArgumentException ex)
            {
                PrintError(StripParameterSuffix(ex.Message));
            }
        }
    }

    public static string ReadValidatedPassword(string label, Func<string, string> validator)
    {
        return ReadUntilValid(label, ReadPassword, validator);
    }

    public static string ReadNewPassword(string label = "Password")
    {
        PrintInfo("Password rule: 8-64 chars with uppercase, lowercase, digit, special char, and no spaces.");
        return ReadValidatedPassword(label, v => InputValidator.ValidatePassword(v));
    }

    public static string StripParameterSuffix(string message)
    {
        var suffixIndex = message.IndexOf(" (Parameter '", StringComparison.Ordinal);
        return suffixIndex >= 0 ? message[..suffixIndex] : message;
    }

    public static void Pause()
    {
        Console.WriteLine();
        Console.Write("Press Enter to continue...");
        Console.ReadLine();
    }

    private static bool TryParseLocalDateTime(string raw, out DateTime utc)
    {
        if (DateTime.TryParseExact(
                raw,
                DateTimeFormat,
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

    private static string CaptureMaskedInput()
    {
        if (Console.IsInputRedirected)
            return Console.ReadLine() ?? string.Empty;

        var chars = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return chars.ToString();
            }

            if (key.Key == ConsoleKey.Backspace && chars.Length > 0)
            {
                chars.Length--;
                Console.Write("\b \b");
                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                chars.Append(key.KeyChar);
                Console.Write('*');
            }
        }
    }

    private static void PrintColored(string message, ConsoleColor color)
    {
        var previous = Console.ForegroundColor;
        Console.ForegroundColor = color;
        Console.WriteLine(message);
        Console.ForegroundColor = previous;
    }

    private static string ReadUntilValid(
        string label,
        Func<string, string> reader,
        Func<string, string> validator)
    {
        while (true)
        {
            var input = reader(label);
            try
            {
                return validator(input);
            }
            catch (ArgumentException ex)
            {
                PrintError(StripParameterSuffix(ex.Message));
            }
        }
    }
}