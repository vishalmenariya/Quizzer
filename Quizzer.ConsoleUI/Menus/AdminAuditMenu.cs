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
                    await MenuRunner.RunSafeAsync(() => ManageAllTestsAsync(admin));
                    break;
                case "2":
                    await MenuRunner.RunSafeAsync(() => ShowRecentLogsAsync(admin));
                    break;
                case "3":
                    await MenuRunner.RunSafeAsync(() => FilterLogsAsync(admin));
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
            var startLocal = t.StartTimeUtc.ToLocalTime().ToString(ConsolePrompt.DateTimeFormat, CultureInfo.InvariantCulture);
            Console.WriteLine(
                $"{i + 1}. {t.Title}{archivedTag} | By: {t.TeacherName} | {t.Status} | {startLocal} | {t.QuestionCount} Qs");
        }

        ConsolePrompt.PrintCancelHint();
        var index = ConsolePrompt.ReadIndexInRange("Test number (0 to cancel)", 0, tests.Count);
        if (index == 0)
            return;

        var selected = tests[index - 1];
        ConsolePrompt.PrintHeader($"TEST ACTIONS - {selected.Title}");
        Console.WriteLine("1. View Test Report & Topic Accuracy");
        Console.WriteLine("2. View Test Leaderboard");
        Console.WriteLine("3. Archive Test");
        Console.WriteLine("0. Back");
        ConsolePrompt.PrintCancelHint();

        var action = ConsolePrompt.ReadLine("Select an option");
        ConsolePrompt.ThrowIfCancelled(action);

        switch (action)
        {
            case "1":
                var report = await _resultService.GetTeacherTestReportAsync(actorId: admin.Id, testId: selected.TestId);
                ReportPrinter.PrintReport(report);
                break;
            case "2":
                var leaderboard = await _resultService.GetLeaderboardAsync(actorId: admin.Id, testId: selected.TestId);
                ReportPrinter.PrintLeaderboard(leaderboard);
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
        if (!ConsolePrompt.ReadConfirmation($"Archive '{test.Title}'?"))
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
        var count = ConsolePrompt.ReadOptionalIndexInRange(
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
        var action = ConsolePrompt.ReadOptionalTrimmed("Action");
        var entityType = ConsolePrompt.ReadOptionalTrimmed("Entity type (e.g. User, Test, Topic, Question, TestAttempt)");
        var fromUtc = ConsolePrompt.ReadOptionalLocalDateTimeAsUtc($"From local ({ConsolePrompt.DateTimeFormat})");
        var toUtc = ReadOptionalEndUtc(fromUtc);
        var limit = ConsolePrompt.ReadOptionalIndexInRange(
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
            var rawEmail = ConsolePrompt.ReadOptionalTrimmed("Actor email");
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
                ConsolePrompt.PrintError(ConsolePrompt.StripParameterSuffix(ex.Message));
            }
        }
    }

    private static DateTime? ReadOptionalEndUtc(DateTime? fromUtc)
    {
        while (true)
        {
            var toUtc = ConsolePrompt.ReadOptionalLocalDateTimeAsUtc($"To local ({ConsolePrompt.DateTimeFormat})");
            if (!toUtc.HasValue || !fromUtc.HasValue || toUtc.Value >= fromUtc.Value)
                return toUtc;

            ConsolePrompt.PrintError("End date/time must be on or after the start date/time.");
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
            var localTime = entry.TimestampUtc.ToLocalTime().ToString(ConsolePrompt.DateTimeWithSecondsFormat, CultureInfo.InvariantCulture);
            Console.WriteLine($"[{localTime}] {entry.Action} | {entry.EntityType} ({entry.EntityId}) | Actor: {entry.ActorLabel}");
            if (!string.IsNullOrWhiteSpace(entry.Details))
                Console.WriteLine($"   Details: {entry.Details}");
        }
    }
}