using Quizzer.ConsoleUI.Helpers;
using Quizzer.Core.Entities;

namespace Quizzer.ConsoleUI.Menus;

public sealed class TeacherMenu
{
    private readonly ProfileMenu _profileMenu;
    private readonly TeacherTestMenu _teacherTestMenu;
    private readonly TeacherReportsMenu _teacherReportsMenu;
    private readonly TeacherAiQuestionsMenu _teacherAiQuestionsMenu;

    public TeacherMenu(
        ProfileMenu profileMenu,
        TeacherTestMenu teacherTestMenu,
        TeacherReportsMenu teacherReportsMenu,
        TeacherAiQuestionsMenu teacherAiQuestionsMenu)
    {
        _profileMenu = profileMenu;
        _teacherTestMenu = teacherTestMenu;
        _teacherReportsMenu = teacherReportsMenu;
        _teacherAiQuestionsMenu = teacherAiQuestionsMenu;
    }

    public async Task ShowAsync(User teacher)
    {
        while (true)
        {
            ConsolePrompt.PrintHeader($"TEACHER DASHBOARD - {teacher.Name}");
            Console.WriteLine("1. Manage Tests & Manual Questions");
            Console.WriteLine("2. View Test Reports & Accuracy");
            Console.WriteLine("3. Generate Questions with AI");
            Console.WriteLine("4. Profile & Security");
            Console.WriteLine("0. Logout");

            var choice = ConsolePrompt.ReadLine("Select an option");
            switch (choice)
            {
                case "1":
                    await _teacherTestMenu.ShowAsync(teacher);
                    break;
                case "2":
                    await _teacherReportsMenu.ShowAsync(teacher);
                    break;
                case "3":
                    await _teacherAiQuestionsMenu.ShowAsync(teacher);
                    break;
                case "4":
                    await _profileMenu.ShowAsync(teacher);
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