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
            ConsoleOutput.PrintHeader($"TEST REPORTS & ACCURACY - {teacher.Name}");
            Console.WriteLine("1. View Test Report & Topic Accuracy");
            Console.WriteLine("2. View Test Leaderboard");
            Console.WriteLine("0. Back");

            var choice = ConsoleInput.ReadLine("Select an option");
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
                    ConsoleOutput.PrintError("Invalid option.");
                    break;
            }
        }
    }

    private async Task ShowReportFlowAsync(User teacher)
    {
        var selectedTest = await SelectTeacherTestAsync(teacher);
        if (selectedTest is null)
            return;

        var report = await _resultService.GetTeacherTestReportAsync(
            actorId: teacher.Id,
            testId: selectedTest.Id);

        ReportPrinter.PrintReport(report);
    }

    private async Task ShowLeaderboardFlowAsync(User teacher)
    {
        var selectedTest = await SelectTeacherTestAsync(teacher);
        if (selectedTest is null)
            return;

        var leaderboard = await _resultService.GetLeaderboardAsync(
            actorId: teacher.Id,
            testId: selectedTest.Id);

        ReportPrinter.PrintLeaderboard(leaderboard);
    }

    private async Task<Test?> SelectTeacherTestAsync(User teacher)
    {
        var tests = await _teacherTestService.GetAllTestsByTeacherAsync(teacher.Id);
        if (tests.Count == 0)
        {
            ConsoleOutput.PrintInfo("You have not created any tests yet.");
            return null;
        }

        var now = _clock.UtcNow;
        ConsoleOutput.PrintFormHeader("SELECT A TEST");
        return ConsolePrompt.SelectOrCancel(
            tests,
            "Test",
            (test, rowNumber) => Console.WriteLine(
                $"{rowNumber}. {test.Title} | {test.GetStatus(now)} | {ConsoleFormat.FormatLocalDateTime(test.Schedule.StartTimeUtc)} | {test.Questions.Count} Qs"));
    }
}