using System.Globalization;
using Quizzer.ConsoleUI.Helpers;
using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.ConsoleUI.Menus;

public sealed class AdminAuditMenu
{
    private const string DateTimeFormat = "yyyy-MM-dd HH:mm";
    private const int DefaultRecentCount = 25;

    private readonly IAdminOversightService _oversightService;
    private readonly IAdminUserService _adminUserService;
    private readonly IResultService _resultService;
    private readonly ITeacherTestService _teacherTestService;

    public AdminAuditMenu(
        IAdminOversightService oversightService,
        IAdminUserService adminUserService,
        IResultService resultService,
        ITeacherTestService teacherTestService)
    {
        _oversightService = oversightService;
        _adminUserService = adminUserService;
        _resultService = resultService;
        _teacherTestService = teacherTestService;
    }

    public async Task ShowAsync(User admin)
    {
        while (true)
        {
            ConsolePrompt.PrintHeader($"ALL TESTS & AUDIT LOGS - {admin.Name}");
            Console.WriteLine("1. View All Tests (Report / Leaderboard / Archive)");
            Console.WriteLine($"2. View Recent Audit Logs (default {DefaultRecentCount})");
            Console.WriteLine("3. Filter Audit Logs");
            Console.WriteLine("0. Back");

            var choice = ConsolePrompt.ReadLine("Select an option");
            switch (choice)
            {
                case "1":
                    await RunSafeAsync(() => ManageAllTestsAsync(admin));
                    break;
                case "2":
                    await RunSafeAsync(() => ShowRecentLogsAsync(admin));
                    break;
                case "3":
                    await RunSafeAsync(() => FilterLogsAsync(admin));
                    break;
                case "0":
                    return;
                default:
                    ConsolePrompt.PrintError("Invalid option.");
                    break;
            }
        }
    }

    private async Task ManageAllTestsAsync(User admin)
    {
        var tests = await _oversightService.GetAllTestsAsync(admin.Id);
        if (tests.Count == 0)
        {
            ConsolePrompt.PrintInfo("No tests exist in the system yet.");
            return;
        }

        ConsolePrompt.PrintHeader("ALL TESTS");
        for (var i = 0; i < tests.Count; i++)
        {
            var t = tests[i];
            var archivedTag = t.IsArchived ? " [ARCHIVED]" : string.Empty;
            var startLocal = t.StartTimeUtc.ToLocalTime().ToString(DateTimeFormat, CultureInfo.InvariantCulture);
            Console.WriteLine(
                $"{i + 1}. {t.Title}{archivedTag} | By: {t.TeacherName} | {t.Status} | {startLocal} | {t.QuestionCount} Qs");
        }

        ConsolePrompt.PrintCancelHint();
        var index = ReadIndexInRange("Test number (0 to cancel)", 0, tests.Count);
        if (index == 0)
            return;

        var selected = tests[index - 1];
        ConsolePrompt.PrintHeader($"TEST ACTIONS - {selected.Title}");
        Console.WriteLine("1. View Test Report & Topic Accuracy");
        Console.WriteLine("2. View Test Leaderboard");
        Console.WriteLine("3. Archive Test");
        Console.WriteLine("0. Back");

        var action = ConsolePrompt.ReadLine("Select an option");
        switch (action)
        {
            case "1":
                var report = await _resultService.GetTeacherTestReportAsync(actorId: admin.Id, testId: selected.TestId);
                PrintReport(report);
                break;
            case "2":
                var leaderboard = await _resultService.GetLeaderboardAsync(actorId: admin.Id, testId: selected.TestId);
                PrintLeaderboard(leaderboard);
                break;
            case "3":
                await ArchiveTestAsync(admin, selected);
                break;
            case "0":
                return;
            default:
                ConsolePrompt.PrintError("Invalid option.");
                break;
        }
    }

    private async Task ArchiveTestAsync(User admin, AdminTestListingItem test)
    {
        var confirm = ConsolePrompt.ReadLine($"Archive '{test.Title}'? (y/n)");
        if (!confirm.Equals("y", StringComparison.OrdinalIgnoreCase))
        {
            ConsolePrompt.PrintInfo("Cancelled.");
            return;
        }

        await _teacherTestService.ArchiveTestAsync(actorId: admin.Id, testId: test.TestId);
        ConsolePrompt.PrintSuccess($"Test '{test.Title}' archived.");
    }

    private async Task ShowRecentLogsAsync(User admin)
    {
        ConsolePrompt.PrintCancelHint();
        var count = ReadOptionalIndexInRange(
            $"Number of recent entries [Enter for {DefaultRecentCount}, max {AuditLogFilter.MaxLimit}]",
            1,
            AuditLogFilter.MaxLimit,
            DefaultRecentCount);

        var logs = await _oversightService.GetRecentAuditLogsAsync(admin.Id, count);
        PrintAuditLogs(logs, $"RECENT AUDIT LOGS (Top {count})");
    }

    private async Task FilterLogsAsync(User admin)
    {
        ConsolePrompt.PrintHeader("FILTER AUDIT LOGS");
        ConsolePrompt.PrintInfo("Press Enter to skip any filter.");
        ConsolePrompt.PrintCancelHint();

        var actorId = await ReadOptionalActorIdAsync(admin);
        ConsolePrompt.PrintInfo($"Known actions: {string.Join(", ", AuditActions.Known)}");
        var action = ReadOptionalTrimmed("Action");
        var entityType = ReadOptionalTrimmed("Entity type (e.g. User, Test, Topic, Question, TestAttempt)");
        var fromUtc = ReadOptionalLocalDateTimeAsUtc($"From local ({DateTimeFormat})");
        var toUtc = ReadOptionalEndUtc(fromUtc);
        var limit = ReadOptionalIndexInRange(
            $"Max rows [Enter for {AuditLogFilter.DefaultLimit}, max {AuditLogFilter.MaxLimit}]",
            1,
            AuditLogFilter.MaxLimit,
            AuditLogFilter.DefaultLimit);

        var filter = new AuditLogFilter
        {
            ActorId = actorId,
            Action = action,
            EntityType = entityType,
            FromUtc = fromUtc,
            ToUtc = toUtc,
            Limit = limit
        };

        var logs = await _oversightService.QueryAuditLogsAsync(admin.Id, filter);
        PrintAuditLogs(logs, "FILTERED AUDIT LOGS");
    }

    private async Task<Guid?> ReadOptionalActorIdAsync(User admin)
    {
        while (true)
        {
            var rawEmail = ReadOptionalTrimmed("Actor email");
            if (rawEmail is null)
                return null;

            try
            {
                var user = await _adminUserService.GetUserByEmailAsync(admin.Id, rawEmail);
                return user.Id;
            }
            catch (UserNotFoundException)
            {
                ConsolePrompt.PrintError($"No user found with email '{rawEmail}'. Try again, leave blank, or type {ConsolePrompt.CancelCommand}.");
            }
            catch (ArgumentException ex)
            {
                ConsolePrompt.PrintError(ex.Message);
            }
        }
    }

    private static DateTime? ReadOptionalEndUtc(DateTime? fromUtc)
    {
        while (true)
        {
            var toUtc = ReadOptionalLocalDateTimeAsUtc($"To local ({DateTimeFormat})");
            if (!toUtc.HasValue || !fromUtc.HasValue || toUtc.Value >= fromUtc.Value)
                return toUtc;

            ConsolePrompt.PrintError("End date/time must be on or after the start date/time.");
        }
    }

    private static DateTime? ReadOptionalLocalDateTimeAsUtc(string label)
    {
        while (true)
        {
            var raw = ConsolePrompt.ReadLine(label);
            ConsolePrompt.ThrowIfCancelled(raw);

            if (string.IsNullOrWhiteSpace(raw))
                return null;

            if (DateTime.TryParseExact(
                    raw,
                    DateTimeFormat,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeLocal,
                    out var localDateTime))
            {
                return localDateTime.ToUniversalTime();
            }

            ConsolePrompt.PrintError($"Invalid date/time format. Use {DateTimeFormat}, press Enter to skip, or type {ConsolePrompt.CancelCommand}.");
        }
    }

    private static string? ReadOptionalTrimmed(string label)
    {
        var raw = ConsolePrompt.ReadLine(label);
        ConsolePrompt.ThrowIfCancelled(raw);
        return string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
    }

    private static int ReadOptionalIndexInRange(string label, int min, int max, int defaultValue)
    {
        while (true)
        {
            var raw = ConsolePrompt.ReadLine(label);
            ConsolePrompt.ThrowIfCancelled(raw);

            if (string.IsNullOrWhiteSpace(raw))
                return defaultValue;

            if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                && value >= min && value <= max)
            {
                return value;
            }

            ConsolePrompt.PrintError($"Enter a whole number between {min} and {max}, press Enter for default, or type {ConsolePrompt.CancelCommand}.");
        }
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

    private static void PrintAuditLogs(IReadOnlyList<AuditLogEntryView> logs, string header)
    {
        ConsolePrompt.PrintHeader(header);
        if (logs.Count == 0)
        {
            ConsolePrompt.PrintInfo("No audit log entries matched.");
            return;
        }

        foreach (var entry in logs)
        {
            var localTime = entry.TimestampUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            Console.WriteLine($"[{localTime}] {entry.Action} | {entry.EntityType} ({entry.EntityId}) | Actor: {entry.ActorLabel}");
            if (!string.IsNullOrWhiteSpace(entry.Details))
                Console.WriteLine($"   Details: {entry.Details}");
        }
    }

    private static void PrintReport(TeacherTestReport report)
    {
        ConsolePrompt.PrintHeader($"REPORT - {report.TestTitle} ({report.Status})");
        Console.WriteLine($"Questions: {report.QuestionCount} | Total Points: {report.TotalPoints:0.##}");
        Console.WriteLine(
            $"Attempts: {report.Counts.TotalAttempts} total ({report.Counts.SubmittedCount} Submitted, {report.Counts.AutoSubmittedCount} AutoSubmitted, {report.Counts.InProgressCount} InProgress)");

        if (report.ScoreStats is null)
        {
            ConsolePrompt.PrintInfo("No finalized attempts yet.");
            return;
        }

        var stats = report.ScoreStats;
        Console.WriteLine(
            $"Scores: Avg {stats.AverageScore:0.##}/{report.TotalPoints:0.##} ({stats.AveragePercentage:0.##}%) | High {stats.HighestScore:0.##} | Low {stats.LowestScore:0.##}");

        ConsolePrompt.PrintHeader("TOPIC ACCURACY (Weakest First)");
        foreach (var topic in report.TopicAccuracies)
            Console.WriteLine($"- {topic.TopicName}: {topic.CorrectCount}/{topic.TotalResponses} ({topic.AccuracyPercentage:0.##}%) | Skipped: {topic.SkippedCount}");
    }

    private static void PrintLeaderboard(LeaderboardView leaderboard)
    {
        ConsolePrompt.PrintHeader($"LEADERBOARD - {leaderboard.TestTitle} ({leaderboard.Status})");
        if (leaderboard.Entries.Count == 0)
        {
            ConsolePrompt.PrintInfo("No finalized attempts yet.");
            return;
        }

        foreach (var entry in leaderboard.Entries)
        {
            Console.WriteLine(
                $"#{entry.Rank} | {entry.StudentName} | {entry.Score:0.##}/{entry.TotalPoints:0.##} ({entry.Percentage:0.##}%) | {entry.Status}");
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