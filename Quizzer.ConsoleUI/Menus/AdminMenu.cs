using Quizzer.ConsoleUI.Helpers;
using Quizzer.Core.Entities;

namespace Quizzer.ConsoleUI.Menus;

public sealed class AdminMenu
{
    private readonly ProfileMenu _profileMenu;
    private readonly AdminUsersMenu _adminUsersMenu;
    private readonly AdminAuditMenu _adminAuditMenu;

    public AdminMenu(
        ProfileMenu profileMenu,
        AdminUsersMenu adminUsersMenu,
        AdminAuditMenu adminAuditMenu)
    {
        _profileMenu = profileMenu;
        _adminUsersMenu = adminUsersMenu;
        _adminAuditMenu = adminAuditMenu;
    }

    public async Task ShowAsync(User admin)
    {
        while (true)
        {
            ConsoleOutput.PrintHeader($"ADMIN DASHBOARD - {admin.Name}");
            Console.WriteLine("1. Manage Users & Roles");
            Console.WriteLine("2. View All Tests & Audit Logs");
            Console.WriteLine("3. Profile & Security");
            Console.WriteLine("0. Logout");

            var choice = ConsoleInput.ReadLine("Select an option");
            switch (choice)
            {
                case "1":
                    await _adminUsersMenu.ShowAsync(admin);
                    break;
                case "2":
                    await _adminAuditMenu.ShowAsync(admin);
                    break;
                case "3":
                    await _profileMenu.ShowAsync(admin);
                    break;
                case "0":
                    ConsoleOutput.PrintInfo("Logged out.");
                    return;
                default:
                    ConsoleOutput.PrintError("Invalid option.");
                    break;
            }
        }
    }
}