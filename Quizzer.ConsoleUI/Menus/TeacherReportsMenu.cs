using System.Globalization;
using Quizzer.ConsoleUI.Helpers;
using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.ConsoleUI.Menus;

public sealed class TeacherReportsMenu
{
    private const string DateTimeFormat = "yyyy-MM-dd HH:mm";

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
                    await RunSafeAsync(() => ShowReportFlowAsync(teacher));
                    break;
                case "2":
                    await RunSafeAsync(() => ShowLeaderboardFlowAsync(teacher));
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

        PrintReport(report);
    }

    private async Task ShowLeaderboardFlowAsync(User teacher)
    {
        var selected = await SelectTeacherTestAsync(teacher);
        if (selected is null)
            return;

        var leaderboard = await _resultService.GetLeaderboardAsync(
            actorId: teacher.Id,
            testId: selected.Id);

        ConsolePrompt.PrintHeader($"LEADERBOARD - {leaderboard.TestTitle} ({leaderboard.Status})");
        if (leaderboard.Entries.Count == 0)
        {
            ConsolePrompt.PrintInfo("No finalized attempts yet.");
            return;
        }

        foreach (var entry in leaderboard.Entries)
        {
            Console.WriteLine(
                $"#{entry.Rank} | {entry.StudentName} | {entry.Score:0.##}/{entry.TotalPoints:0.##} ({entry.Percentage:0.##}%) | {FormatDuration(entry.TimeTaken)} | {entry.Status}");
        }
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
            var startLocal = t.Schedule.StartTimeUtc.ToLocalTime().ToString(DateTimeFormat, CultureInfo.InvariantCulture);
            Console.WriteLine($"{i + 1}. {t.Title} | {t.GetStatus(now)} | {startLocal} | {t.Questions.Count} Qs");
        }

        ConsolePrompt.PrintCancelHint();
        var index = ReadIndexInRange("Test number (0 to cancel)", 0, tests.Count);
        return index == 0 ? null : tests[index - 1];
    }

    private static void PrintReport(TeacherTestReport report)
    {
        ConsolePrompt.PrintHeader($"REPORT - {report.TestTitle} ({report.Status})");
        Console.WriteLine($"Questions: {report.QuestionCount} | Total Points: {report.TotalPoints:0.##}");
        Console.WriteLine(
            $"Attempts: {report.Counts.TotalAttempts} total ({report.Counts.SubmittedCount} Submitted, {report.Counts.AutoSubmittedCount} AutoSubmitted, {report.Counts.InProgressCount} InProgress)");

        if (report.ScoreStats is null)
        {
            ConsolePrompt.PrintInfo("No finalized attempts yet to calculate score statistics or accuracy.");
            return;
        }

        var stats = report.ScoreStats;
        Console.WriteLine(
            $"Scores: Avg {stats.AverageScore:0.##}/{report.TotalPoints:0.##} ({stats.AveragePercentage:0.##}%) | High {stats.HighestScore:0.##} | Low {stats.LowestScore:0.##} | Avg Time {FormatDuration(stats.AverageTimeTaken)}");

        ConsolePrompt.PrintHeader("TOPIC ACCURACY (Weakest First)");
        foreach (var topic in report.TopicAccuracies)
        {
            Console.WriteLine(
                $"- {topic.TopicName}: {topic.CorrectCount}/{topic.TotalResponses} ({topic.AccuracyPercentage:0.##}%) | {topic.QuestionCount} Qs | Skipped: {topic.SkippedCount}");
        }

        ConsolePrompt.PrintHeader("QUESTION ACCURACY (Hardest First)");
        for (var i = 0; i < report.QuestionAccuracies.Count; i++)
        {
            var q = report.QuestionAccuracies[i];
            var preview = q.QuestionText.Length <= 65 ? q.QuestionText : $"{q.QuestionText[..65]}...";
            Console.WriteLine(
                $"{i + 1}. [{q.AccuracyPercentage:0.##}%] ({q.TopicName}) {q.CorrectCount}/{q.TotalResponses} right, {q.SkippedCount} skipped — {preview}");
        }
    }

    private static string FormatDuration(TimeSpan duration)
    {
        return duration.TotalHours >= 1
            ? duration.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)
            : duration.ToString(@"mm\:ss", CultureInfo.InvariantCulture);
    }

    private static int ReadIndexInRange(string label, int min, int max)
    {
        while (true)
        {
            var raw = ConsolePrompt.ReadRequired(label);
            if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                && value >= min && value <= max)
            {
                return value;
            }

            ConsolePrompt.PrintError($"Enter a whole number between {min} and {max}.");
        }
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