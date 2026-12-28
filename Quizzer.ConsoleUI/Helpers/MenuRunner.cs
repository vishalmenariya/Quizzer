using Quizzer.Core.Exceptions;

namespace Quizzer.ConsoleUI.Helpers;

public static class MenuRunner
{
    public static async Task RunSafeAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (InputCancelledException)
        {
            ConsoleOutput.PrintInfo("Cancelled.");
            return;
        }
        catch (Exception ex) when (ex is DomainException or ArgumentException)
        {
            ConsoleOutput.PrintError(ex.Message);
        }

        ConsoleOutput.Pause();
    }

    public static async Task<T?> TryRunAsync<T>(Func<Task<T?>> action) where T : class
    {
        try
        {
            return await action();
        }
        catch (InputCancelledException)
        {
            ConsoleOutput.PrintInfo("Cancelled.");
            return null;
        }
        catch (Exception ex) when (ex is DomainException or ArgumentException)
        {
            ConsoleOutput.PrintError(ex.Message);
            ConsoleOutput.Pause();
            return null;
        }
    }
}