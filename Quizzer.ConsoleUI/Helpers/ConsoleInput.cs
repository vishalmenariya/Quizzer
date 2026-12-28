using System.Text;

namespace Quizzer.ConsoleUI.Helpers;

public static class ConsoleInput
{
    public const string CancelCommand = "/cancel";

    public static string ReadRequired(string label) =>
        ReadNonEmpty(() => ReadLine(label), $"{label} cannot be empty.");

    public static string ReadPassword(string label) =>
        ReadNonEmpty(() => ReadMaskedLine(label), "Password cannot be empty.");

    public static string? ReadOptionalTrimmed(string label)
    {
        var raw = ReadLine(label);
        ThrowIfCancelled(raw);
        return string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
    }

    private static string ReadNonEmpty(Func<string> reader, string emptyErrorMessage)
    {
        while (true)
        {
            var value = reader();
            ThrowIfCancelled(value);

            if (!string.IsNullOrWhiteSpace(value))
                return value;

            ConsoleOutput.PrintError(emptyErrorMessage);
        }
    }

    public static string ReadLine(string label)
    {
        Console.Write($"{label}: ");
        return (Console.ReadLine() ?? string.Empty).Trim();
    }

    private static string ReadMaskedLine(string label)
    {
        Console.Write($"{label}: ");
        return CaptureMaskedInput();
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

    public static void ThrowIfCancelled(string input)
    {
        if (IsCancelCommand(input))
            throw new InputCancelledException();
    }

    public static bool IsCancelCommand(string input) =>
        string.Equals(input.Trim(), CancelCommand, StringComparison.OrdinalIgnoreCase);
}