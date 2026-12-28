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
        var userInput = ReadLine(label);
        ThrowIfCancelled(userInput);
        return string.IsNullOrWhiteSpace(userInput) ? null : userInput;
    }

    private static string ReadNonEmpty(Func<string> reader, string emptyErrorMessage)
    {
        while (true)
        {
            var enteredText = reader();
            ThrowIfCancelled(enteredText);

            if (!string.IsNullOrWhiteSpace(enteredText))
                return enteredText;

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

        var passwordBuffer = new StringBuilder();
        while (true)
        {
            var pressedKey = Console.ReadKey(intercept: true);
            if (pressedKey.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return passwordBuffer.ToString();
            }

            if (pressedKey.Key == ConsoleKey.Backspace && passwordBuffer.Length > 0)
            {
                passwordBuffer.Length--;
                Console.Write("\b \b");
                continue;
            }

            if (!char.IsControl(pressedKey.KeyChar))
            {
                passwordBuffer.Append(pressedKey.KeyChar);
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