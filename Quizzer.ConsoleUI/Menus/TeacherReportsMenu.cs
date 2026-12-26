using System.Globalization;
using Quizzer.ConsoleUI.Helpers;
using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Interfaces;

namespace Quizzer.ConsoleUI.Menus;

public sealed class TeacherReportsMenu
{
    private readonly IResultService _resultService;
    private readonly ITeacherTestService _teacherTestService;
    private readonly IClock _clock;

    public TeacherReportsMenu(
        IResultService resultService,
        ITeacherTestService teacherTestService,
        IClock clock)
    {
        _resultService = resultService;
        _teacherTestService = teacherTestService;
        _clock = clock;
    }

    public async Task ShowAsync(User teacher)
    {
        while (true)
        {
            ConsolePrompt.PrintHeader($"TEST REPORTS & ACCURACY - {teacher.Name}");
            Console.WriteLine("1. View Test Report & Topic Accuracy");
            Console.WriteLine("2. View Test Leaderboard");
            Console.WriteLine("0. Back");

            var choice = ConsolePrompt.ReadLine("Select an option");
            switch (choice)
            {
                case "1":
                    await MenuRunner.RunSafeAsync(() => ShowReportFlowAsync(teacher));
                    break;
                case "2":
                    await MenuRunner.RunSafeAsync(() => ShowLeaderboardFlowAsync(teacher));
                    break;
                case "0":
                    return;
                default:
                    ConsolePrompt.PrintError("Invalid option.");
                    break;
            }
        }
    }

    private async Task ShowReportFlowAsync(User teacher)
    {
        var selected = await SelectTeacherTestAsync(teacher);
        if (selected is null)
            return;

        var report = await _resultService.GetTeacherTestReportAsync(
            actorId: teacher.Id,
            testId: selected.Id);

        ReportPrinter.PrintReport(report);
    }

    private async Task ShowLeaderboardFlowAsync(User teacher)
    {
        var selected = await SelectTeacherTestAsync(teacher);
        if (selected is null)
            return;

        var leaderboard = await _resultService.GetLeaderboardAsync(
            actorId: teacher.Id,
            testId: selected.Id);

        ReportPrinter.PrintLeaderboard(leaderboard);
    }

    private async Task<Test?> SelectTeacherTestAsync(User teacher)
    {
        var tests = await _teacherTestService.GetAllTestsByTeacherAsync(teacher.Id);
        if (tests.Count == 0)
        {
            ConsolePrompt.PrintInfo("You have not created any tests yet.");
            return null;
        }

        var now = _clock.UtcNow;
        ConsolePrompt.PrintHeader("SELECT A TEST");
        for (var i = 0; i < tests.Count; i++)
        {
            var t = tests[i];
            var startLocal = t.Schedule.StartTimeUtc.ToLocalTime().ToString(ConsolePrompt.DateTimeFormat, CultureInfo.InvariantCulture);
            Console.WriteLine($"{i + 1}. {t.Title} | {t.GetStatus(now)} | {startLocal} | {t.Questions.Count} Qs");
        }

        ConsolePrompt.PrintCancelHint();
        var index = ConsolePrompt.ReadIndexInRange("Test number (0 to cancel)", 0, tests.Count);
        return index == 0 ? null : tests[index - 1];
    }
}