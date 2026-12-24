using System.Text;
using Quizzer.Core.Common;

namespace Quizzer.ConsoleUI.Helpers;

public static class ConsolePrompt
{
    public const string CancelCommand = "/cancel";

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

    public static string ReadValidatedPassword(string label, Func<string, string> validator)
    {
        return ReadUntilValid(label, ReadPassword, validator);
    }

    public static string ReadNewPassword(string label = "Password")
    {
        PrintInfo("Password rule: 8-64 chars with uppercase, lowercase, digit, special char, and no spaces.");
        return ReadValidatedPassword(label, v => InputValidator.ValidatePassword(v));
    }

    public static void Pause()
    {
        Console.WriteLine();
        Console.Write("Press Enter to continue...");
        Console.ReadLine();
    }

    private static string CaptureMaskedInput()
    {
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

    private static string StripParameterSuffix(string message)
    {
        var suffixIndex = message.IndexOf(" (Parameter '", StringComparison.Ordinal);
        return suffixIndex >= 0 ? message[..suffixIndex] : message;
    }
}