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
            ConsoleOutput.PrintHeader($"ALL TESTS & AUDIT LOGS - {admin.Name}");
            Console.WriteLine("1. View All Tests (Report / Leaderboard / Archive)");
            Console.WriteLine($"2. View Recent Audit Logs (default {DefaultRecentCount})");
            Console.WriteLine("3. Filter Audit Logs");
            Console.WriteLine("0. Back");

            var choice = ConsoleInput.ReadLine("Select an option");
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
                    ConsoleOutput.PrintError("Invalid option.");
                    break;
            }
        }
    }

    private async Task ManageAllTestsAsync(User admin)
    {
        var tests = await _oversightService.GetAllTestsAsync(admin.Id);
        if (tests.Count == 0)
        {
            ConsoleOutput.PrintInfo("No tests exist in the system yet.");
            return;
        }

        ConsoleOutput.PrintFormHeader("ALL TESTS");
        var selectedTest = ConsolePrompt.SelectOrCancel(tests, "Test", PrintTestRow);
        if (selectedTest is null)
            return;

        await HandleTestActionAsync(admin, selectedTest);
    }

    private static void PrintTestRow(AdminTestListingItem test, int number)
    {
        var archivedTag = test.IsArchived ? " [ARCHIVED]" : string.Empty;
        var startTimeLocal = ConsoleFormat.FormatLocalDateTime(test.StartTimeUtc);
        Console.WriteLine(
            $"{number}. {test.Title}{archivedTag} | By: {test.TeacherName} | {test.Status} | {startTimeLocal} | {test.QuestionCount} Qs");
    }

    private async Task HandleTestActionAsync(User admin, AdminTestListingItem selectedTest)
    {
        ConsoleOutput.PrintFormHeader($"TEST ACTIONS - {selectedTest.Title}");
        Console.WriteLine("1. View Test Report & Topic Accuracy");
        Console.WriteLine("2. View Test Leaderboard");
        Console.WriteLine("3. Archive Test");
        Console.WriteLine("0. Back");

        var selectedOption = ConsoleInput.ReadLine("Select an option");
        ConsoleInput.ThrowIfCancelled(selectedOption);

        switch (selectedOption)
        {
            case "1":
                var report = await _resultService.GetTeacherTestReportAsync(actorId: admin.Id, testId: selectedTest.TestId);
                ReportPrinter.PrintReport(report);
                break;
            case "2":
                var leaderboard = await _resultService.GetLeaderboardAsync(actorId: admin.Id, testId: selectedTest.TestId);
                ReportPrinter.PrintLeaderboard(leaderboard);
                break;
            case "3":
                await ArchiveTestAsync(admin, selectedTest);
                break;
            case "0":
                return;
            default:
                ConsoleOutput.PrintError("Invalid option.");
                break;
        }
    }

    private async Task ArchiveTestAsync(User admin, AdminTestListingItem test)
    {
        if (!ConsolePrompt.ConfirmAction($"Archive '{test.Title}'?"))
            return;

        await _teacherTestService.ArchiveTestAsync(actorId: admin.Id, testId: test.TestId);
        ConsoleOutput.PrintSuccess($"Test '{test.Title}' archived.");
    }

    private async Task ShowRecentLogsAsync(User admin)
    {
        ConsoleOutput.PrintCancelHint();
        var entryCount = ConsolePrompt.ReadOptionalIndexInRange(
            $"Number of recent entries [Enter for {DefaultRecentCount}, max {AuditLogFilter.MaxLimit}]",
            1,
            AuditLogFilter.MaxLimit,
            DefaultRecentCount);

        var recentLogs = await _oversightService.GetRecentAuditLogsAsync(admin.Id, entryCount);
        PrintAuditLogs(recentLogs, $"RECENT AUDIT LOGS (Top {entryCount})");
    }

    private async Task FilterLogsAsync(User admin)
    {
        ConsoleOutput.PrintFormHeader("FILTER AUDIT LOGS");
        ConsoleOutput.PrintInfo("Press Enter to skip any filter.");

        var actorId = await ReadOptionalActorIdAsync(admin);
        ConsoleOutput.PrintInfo($"Known actions: {string.Join(", ", AuditActions.Known)}");
        var auditAction = ConsoleInput.ReadOptionalTrimmed("Action");
        var entityType = ConsoleInput.ReadOptionalTrimmed("Entity type (e.g. User, Test, Topic, Question, TestAttempt)");
        var fromUtc = ConsolePrompt.ReadOptionalLocalDateTimeAsUtc($"From local ({ConsoleFormat.DateTimeFormat})");
        var toUtc = ReadOptionalEndUtc(fromUtc);
        var maxRows = ConsolePrompt.ReadOptionalIndexInRange(
            $"Max rows [Enter for {AuditLogFilter.DefaultLimit}, max {AuditLogFilter.MaxLimit}]",
            1,
            AuditLogFilter.MaxLimit,
            AuditLogFilter.DefaultLimit);

        var filter = new AuditLogFilter
        {
            ActorId = actorId,
            Action = auditAction,
            EntityType = entityType,
            FromUtc = fromUtc,
            ToUtc = toUtc,
            Limit = maxRows
        };

        var filteredLogs = await _oversightService.QueryAuditLogsAsync(admin.Id, filter);
        PrintAuditLogs(filteredLogs, "FILTERED AUDIT LOGS");
    }

    private async Task<Guid?> ReadOptionalActorIdAsync(User admin)
    {
        while (true)
        {
            var actorEmail = ConsoleInput.ReadOptionalTrimmed("Actor email");
            if (actorEmail is null)
                return null;

            try
            {
                var matchedUser = await _adminUserService.GetUserByEmailAsync(admin.Id, actorEmail);
                return matchedUser.Id;
            }
            catch (UserNotFoundException)
            {
                ConsoleOutput.PrintError($"No user found with email '{actorEmail}'. Try again, leave blank, or type {ConsoleInput.CancelCommand}.");
            }
            catch (ArgumentException ex)
            {
                ConsoleOutput.PrintError(ConsoleFormat.StripParameterSuffix(ex.Message));
            }
        }
    }

    private static DateTime? ReadOptionalEndUtc(DateTime? fromUtc)
    {
        while (true)
        {
            var toUtc = ConsolePrompt.ReadOptionalLocalDateTimeAsUtc($"To local ({ConsoleFormat.DateTimeFormat})");
            if (!toUtc.HasValue || !fromUtc.HasValue || toUtc.Value >= fromUtc.Value)
                return toUtc;

            ConsoleOutput.PrintError("End date/time must be on or after the start date/time.");
        }
    }

    private static void PrintAuditLogs(IReadOnlyList<AuditLogEntryView> logs, string header)
    {
        ConsoleOutput.PrintHeader(header);
        if (logs.Count == 0)
        {
            ConsoleOutput.PrintInfo("No audit log entries matched.");
            return;
        }

        foreach (var entry in logs)
        {
            var timestampLocal = ConsoleFormat.FormatLocalDateTimeWithSeconds(entry.TimestampUtc);
            Console.WriteLine($"[{timestampLocal}] {entry.Action} | {entry.EntityType} ({entry.EntityId}) | Actor: {entry.ActorLabel}");
            if (!string.IsNullOrWhiteSpace(entry.Details))
                Console.WriteLine($"   Details: {entry.Details}");
        }
    }
}