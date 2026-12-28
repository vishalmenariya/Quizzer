namespace Quizzer.ConsoleUI.Helpers;

public static class ConsoleOutput
{
    public static void PrintFormHeader(string title)
    {
        PrintHeader(title);
        PrintCancelHint();
    }

    public static void PrintHeader(string title)
    {
        Console.WriteLine();
        Console.WriteLine($"=== {title} ===");
    }

    public static void PrintCancelHint() =>
        PrintInfo($"Type {ConsoleInput.CancelCommand} at any prompt to cancel.");

    public static void PrintSuccess(string message) => PrintColored(message, ConsoleColor.Green);

    public static void PrintError(string message) => PrintColored(message, ConsoleColor.Red);

    public static void PrintInfo(string message) => PrintColored(message, ConsoleColor.Cyan);

    private static void PrintColored(string message, ConsoleColor color)
    {
        var previousColor = Console.ForegroundColor;
        Console.ForegroundColor = color;
        Console.WriteLine(message);
        Console.ForegroundColor = previousColor;
    }

    public static void Pause()
    {
        Console.WriteLine();
        Console.Write("Press Enter to continue...");
        Console.ReadLine();
    }
}