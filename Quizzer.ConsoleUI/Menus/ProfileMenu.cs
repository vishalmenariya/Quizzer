using Quizzer.ConsoleUI.Helpers;
using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.ConsoleUI.Menus;

public sealed class ProfileMenu
{
    private readonly IAuthService _authService;

    public ProfileMenu(IAuthService authService)
    {
        _authService = authService;
    }

    public async Task ShowAsync(User currentUser)
    {
        while (true)
        {
            ConsolePrompt.PrintHeader($"PROFILE - {currentUser.Name} ({currentUser.Email})");
            Console.WriteLine("1. Update Name");
            Console.WriteLine("2. Change Password");
            Console.WriteLine("0. Back");

            var choice = ConsolePrompt.ReadLine("Select an option");
            switch (choice)
            {
                case "1":
                    await RunSafeAsync(() => UpdateNameAsync(currentUser));
                    break;
                case "2":
                    await RunSafeAsync(() => ChangePasswordAsync(currentUser));
                    break;
                case "0":
                    return;
                default:
                    ConsolePrompt.PrintError("Invalid option.");
                    break;
            }
        }
    }

    private async Task UpdateNameAsync(User currentUser)
    {
        ConsolePrompt.PrintCancelHint();
        var newName = ConsolePrompt.ReadValidated("New name", v => InputValidator.ValidateName(v));
        await _authService.UpdateProfileNameAsync(currentUser.Id, newName);
        ConsolePrompt.PrintSuccess($"Name updated to {newName}.");
    }

    private async Task ChangePasswordAsync(User currentUser)
    {
        ConsolePrompt.PrintCancelHint();
        var currentPassword = ConsolePrompt.ReadPassword("Current password");
        var newPassword = ConsolePrompt.ReadNewPassword("New password");

        var request = new ChangePasswordRequest(currentUser.Id, currentPassword, newPassword);
        await _authService.ChangePasswordAsync(request);
        ConsolePrompt.PrintSuccess("Password changed successfully.");
    }

    private static async Task RunSafeAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (InputCancelledException)
        {
            ConsolePrompt.PrintInfo("Cancelled.");
            return;
        }
        catch (Exception ex) when (ex is DomainException or ArgumentException)
        {
            ConsolePrompt.PrintError(ex.Message);
        }

        ConsolePrompt.Pause();
    }
}