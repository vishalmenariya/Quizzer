using Quizzer.ConsoleUI.Helpers;
using Quizzer.Core.Entities;

namespace Quizzer.ConsoleUI.Menus;

public sealed class StudentMenu
{
    private readonly ProfileMenu _profileMenu;
    private readonly StudentTestMenu _studentTestMenu;

    public StudentMenu(ProfileMenu profileMenu, StudentTestMenu studentTestMenu)
    {
        _profileMenu = profileMenu;
        _studentTestMenu = studentTestMenu;
    }

    public async Task ShowAsync(User student)
    {
        while (true)
        {
            ConsolePrompt.PrintHeader($"STUDENT DASHBOARD - {student.Name}");
            Console.WriteLine("1. Upcoming, Live Tests & Attempt History");
            Console.WriteLine("2. View Results & Leaderboard (Coming in M5)");
            Console.WriteLine("3. Profile & Security");
            Console.WriteLine("0. Logout");

            var choice = ConsolePrompt.ReadLine("Select an option");
            switch (choice)
            {
                case "1":
                    await _studentTestMenu.ShowAsync(student);
                    break;
                case "2":
                    ConsolePrompt.PrintInfo("This module will be enabled in an upcoming milestone.");
                    ConsolePrompt.Pause();
                    break;
                case "3":
                    await _profileMenu.ShowAsync(student);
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