using Quizzer.ConsoleUI.Helpers;
using Quizzer.Core.Entities;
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
            ConsoleOutput.PrintHeader($"PROFILE - {currentUser.Name} ({currentUser.Email})");
            Console.WriteLine("1. Update Name");
            Console.WriteLine("2. Change Password");
            Console.WriteLine("0. Back");

            var choice = ConsoleInput.ReadLine("Select an option");
            switch (choice)
            {
                case "1":
                    await MenuRunner.RunSafeAsync(() => UpdateNameAsync(currentUser));
                    break;
                case "2":
                    await MenuRunner.RunSafeAsync(() => ChangePasswordAsync(currentUser));
                    break;
                case "0":
                    return;
                default:
                    ConsoleOutput.PrintError("Invalid option.");
                    break;
            }
        }
    }

    private async Task UpdateNameAsync(User currentUser)
    {
        ConsoleOutput.PrintCancelHint();
        var newName = ConsolePrompt.ReadName("New name");
        await _authService.UpdateProfileNameAsync(currentUser.Id, newName);
        ConsoleOutput.PrintSuccess($"Name updated to {newName}.");
    }

    private async Task ChangePasswordAsync(User currentUser)
    {
        ConsoleOutput.PrintCancelHint();
        var currentPassword = ConsoleInput.ReadPassword("Current password");
        var newPassword = ConsolePrompt.ReadNewPassword("New password");

        var request = new ChangePasswordRequest(currentPassword, newPassword);
        await _authService.ChangePasswordAsync(currentUser.Id, request);
        ConsoleOutput.PrintSuccess("Password changed successfully.");
    }
}