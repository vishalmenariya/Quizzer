using Quizzer.ConsoleUI.Helpers;
using Quizzer.Core.Entities;

namespace Quizzer.ConsoleUI.Menus;

public sealed class StudentMenu
{
    private readonly ProfileMenu _profileMenu;
    private readonly StudentTestMenu _studentTestMenu;
    private readonly StudentResultsMenu _studentResultsMenu;

    public StudentMenu(
        ProfileMenu profileMenu,
        StudentTestMenu studentTestMenu,
        StudentResultsMenu studentResultsMenu)
    {
        _profileMenu = profileMenu;
        _studentTestMenu = studentTestMenu;
        _studentResultsMenu = studentResultsMenu;
    }

    public async Task ShowAsync(User student)
    {
        while (true)
        {
            ConsolePrompt.PrintHeader($"STUDENT DASHBOARD - {student.Name}");
            Console.WriteLine("1. Upcoming, Live Tests & Attempt History");
            Console.WriteLine("2. View Results & Leaderboard");
            Console.WriteLine("3. Profile & Security");
            Console.WriteLine("0. Logout");

            var choice = ConsolePrompt.ReadLine("Select an option");
            switch (choice)
            {
                case "1":
                    await _studentTestMenu.ShowAsync(student);
                    break;
                case "2":
                    await _studentResultsMenu.ShowAsync(student);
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