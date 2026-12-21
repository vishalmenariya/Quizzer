using Quizzer.ConsoleUI.Helpers;
using Quizzer.Core.Entities;

namespace Quizzer.ConsoleUI.Menus;

public sealed class AdminMenu
{
    private readonly ProfileMenu _profileMenu;

    public AdminMenu(ProfileMenu profileMenu)
    {
        _profileMenu = profileMenu;
    }

    public async Task ShowAsync(User admin)
    {
        while (true)
        {
            ConsolePrompt.PrintHeader($"ADMIN DASHBOARD - {admin.Name}");
            Console.WriteLine("1. Manage Users & Roles (Coming in M6)");
            Console.WriteLine("2. View All Tests & Audit Logs (Coming in M6)");
            Console.WriteLine("3. Profile & Security");
            Console.WriteLine("0. Logout");

            var choice = ConsolePrompt.ReadLine("Select an option");
            switch (choice)
            {
                case "1":
                case "2":
                    ConsolePrompt.PrintInfo("This module will be enabled in an upcoming milestone.");
                    ConsolePrompt.Pause();
                    break;
                case "3":
                    await _profileMenu.ShowAsync(admin);
                    break;
                case "0":
                    ConsolePrompt.PrintInfo("Logged out.");
                    return;
                default:
                    ConsolePrompt.PrintError("Invalid option.");
                    break;
            }
        }
    }
}