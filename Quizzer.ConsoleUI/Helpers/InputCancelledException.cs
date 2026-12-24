namespace Quizzer.ConsoleUI.Helpers;

public sealed class InputCancelledException : Exception
{
    public InputCancelledException() : base("Operation cancelled.")
    {
    }
}