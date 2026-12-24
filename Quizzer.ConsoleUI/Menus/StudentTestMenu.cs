using System.Globalization;
using Quizzer.ConsoleUI.Helpers;
using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.ConsoleUI.Menus;

public sealed class StudentTestMenu
{
    private const string DateTimeFormat = "yyyy-MM-dd HH:mm";

    private readonly IStudentTestService _studentTestService;
    private readonly IClock _clock;

    public StudentTestMenu(IStudentTestService studentTestService, IClock clock)
    {
        _studentTestService = studentTestService;
        _clock = clock;
    }

    public async Task ShowAsync(User student)
    {
        while (true)
        {
            ConsolePrompt.PrintHeader($"STUDENT TESTS - {student.Name}");
            Console.WriteLine("1. Browse Upcoming & Live Tests");
            Console.WriteLine("2. Start or Resume a Live Test");
            Console.WriteLine("3. View My Attempt History");
            Console.WriteLine("0. Back");

            var choice = ConsolePrompt.ReadLine("Select an option");
            switch (choice)
            {
                case "1":
                    await RunSafeAsync(() => ListAvailableTestsAsync(student));
                    break;
                case "2":
                    await StartOrResumeFlowAsync(student);
                    break;
                case "3":
                    await RunSafeAsync(() => ShowAttemptHistoryAsync(student));
                    break;
                case "0":
                    return;
                default:
                    ConsolePrompt.PrintError("Invalid option.");
                    break;
            }
        }
    }

    private async Task ListAvailableTestsAsync(User student)
    {
        ConsolePrompt.PrintHeader("UPCOMING & LIVE TESTS");
        var tests = await _studentTestService.GetAvailableTestsAsync(student.Id);
        if (tests.Count == 0)
        {
            ConsolePrompt.PrintInfo("No upcoming or live tests are available right now.");
            return;
        }

        PrintListings(tests);
    }

    private async Task StartOrResumeFlowAsync(User student)
    {
        IReadOnlyList<StudentTestListingItem> tests;
        try
        {
            tests = await _studentTestService.GetAvailableTestsAsync(student.Id);
        }
        catch (Exception ex) when (ex is DomainException or ArgumentException)
        {
            ConsolePrompt.PrintError(ex.Message);
            ConsolePrompt.Pause();
            return;
        }

        var liveTests = tests
            .Where(t => t.Status == TestStatus.Live && t.AttemptStatus is null or AttemptStatus.InProgress)
            .ToList();

        if (liveTests.Count == 0)
        {
            ConsolePrompt.PrintInfo("No live tests are open for you right now.");
            ConsolePrompt.Pause();
            return;
        }

        ConsolePrompt.PrintHeader("SELECT A LIVE TEST");
        PrintListings(liveTests);
        ConsolePrompt.PrintCancelHint();

        int index;
        try
        {
            index = ReadIndexInRange("Test number (0 to cancel)", 0, liveTests.Count);
        }
        catch (InputCancelledException)
        {
            ConsolePrompt.PrintInfo("Cancelled.");
            return;
        }

        if (index == 0)
            return;

        var selected = liveTests[index - 1];
        StudentAttemptSession session;
        try
        {
            session = await _studentTestService.StartOrResumeAttemptAsync(
                studentId: student.Id,
                testId: selected.TestId);
        }
        catch (Exception ex) when (ex is DomainException or ArgumentException)
        {
            ConsolePrompt.PrintError(ex.Message);
            ConsolePrompt.Pause();
            return;
        }

        if (session.Attempt.Status != AttemptStatus.InProgress)
        {
            ConsolePrompt.PrintInfo("Time expired since your last session. Your attempt was automatically submitted.");
            ConsolePrompt.PrintSuccess($"Final Score: {session.Attempt.Score:0.##} / {session.TotalPoints:0.##}");
            ConsolePrompt.Pause();
            return;
        }

        await RunAttemptLoopAsync(session, student);
    }

    private async Task RunAttemptLoopAsync(StudentAttemptSession session, User student)
    {
        var questions = session.Questions;
        var selections = questions.ToDictionary(q => q.Id, q => q.SelectedOptionId);
        var state = new ActiveAttemptState(session.Attempt.Id, student.Id, selections);
        var currentIndex = 0;

        ConsolePrompt.PrintInfo("Timer runs continuously in real time. Answers save automatically when selected.");

        while (true)
        {
            var remaining = session.EffectiveDeadlineUtc - _clock.UtcNow;
            if (remaining < TimeSpan.Zero)
            {
                await AutoFinalizeAndPrintAsync(state);
                return;
            }

            var question = questions[currentIndex];
            var screen = new QuestionScreenContext(currentIndex, remaining);
            PrintQuestionScreen(session, state, screen);

            var rawAction = ConsolePrompt.ReadLine("Action").Trim();
            if (rawAction.Equals("Q", StringComparison.OrdinalIgnoreCase))
            {
                ConsolePrompt.PrintInfo("Progress saved. Your timer continues running until the deadline.");
                ConsolePrompt.Pause();
                return;
            }

            if (rawAction.Equals("N", StringComparison.OrdinalIgnoreCase))
            {
                if (currentIndex < questions.Count - 1)
                    currentIndex++;
                else
                    ConsolePrompt.PrintInfo("You are on the last question.");
                continue;
            }

            if (rawAction.Equals("P", StringComparison.OrdinalIgnoreCase))
            {
                if (currentIndex > 0)
                    currentIndex--;
                else
                    ConsolePrompt.PrintInfo("You are on the first question.");
                continue;
            }

            if (rawAction.Equals("J", StringComparison.OrdinalIgnoreCase))
            {
                var target = TryReadJumpTarget(questions.Count);
                if (target.HasValue)
                    currentIndex = target.Value;
                continue;
            }

            if (rawAction.Equals("C", StringComparison.OrdinalIgnoreCase))
            {
                var expired = await TrySaveAnswerAsync(state, question.Id, null);
                if (expired)
                    return;
                continue;
            }

            if (rawAction.Equals("S", StringComparison.OrdinalIgnoreCase))
            {
                var answeredCount = state.Selections.Values.Count(id => id.HasValue);
                var submitted = await TryManualSubmitAsync(state, questions.Count - answeredCount);
                if (submitted)
                    return;
                continue;
            }

            if (int.TryParse(rawAction, NumberStyles.Integer, CultureInfo.InvariantCulture, out var optionNum)
                && optionNum >= 1 && optionNum <= question.Options.Count)
            {
                var optionId = question.Options[optionNum - 1].Id;
                var expired = await TrySaveAnswerAsync(state, question.Id, optionId);
                if (expired)
                    return;

                if (currentIndex < questions.Count - 1)
                    currentIndex++;
                continue;
            }

            ConsolePrompt.PrintError($"Invalid input. Enter 1-{question.Options.Count}, C, P, N, J, S, or Q.");
        }
    }

    private static int? TryReadJumpTarget(int questionCount)
    {
        try
        {
            return ReadIndexInRange(
                $"Jump to question (1-{questionCount}, or {ConsolePrompt.CancelCommand})",
                1,
                questionCount) - 1;
        }
        catch (InputCancelledException)
        {
            ConsolePrompt.PrintInfo("Jump cancelled.");
            return null;
        }
    }

    private async Task<bool> TrySaveAnswerAsync(
        ActiveAttemptState state,
        Guid questionId,
        Guid? selectedOptionId)
    {
        try
        {
            var request = new SaveAnswerRequest(state.AttemptId, questionId, selectedOptionId);
            await _studentTestService.SaveAnswerAsync(state.StudentId, request);
            state.Selections[questionId] = selectedOptionId;
            return false;
        }
        catch (AttemptExpiredException ex)
        {
            ConsolePrompt.PrintError(ex.Message);
            await PrintAttemptOutcomeAsync(state);
            ConsolePrompt.Pause();
            return true;
        }
        catch (Exception ex) when (ex is DomainException or ArgumentException)
        {
            ConsolePrompt.PrintError(ex.Message);
            return false;
        }
    }

    private async Task<bool> TryManualSubmitAsync(ActiveAttemptState state, int unansweredCount)
    {
        var warning = unansweredCount > 0
            ? $"You have {unansweredCount} unanswered question(s). Submit anyway? (y/n)"
            : "Submit test now? You cannot change answers afterwards. (y/n)";

        var confirm = ConsolePrompt.ReadLine(warning);
        if (!confirm.Equals("y", StringComparison.OrdinalIgnoreCase))
            return false;

        await AutoFinalizeAndPrintAsync(state);
        return true;
    }

    private async Task AutoFinalizeAndPrintAsync(ActiveAttemptState state)
    {
        try
        {
            var summary = await _studentTestService.SubmitAttemptAsync(
                studentId: state.StudentId,
                attemptId: state.AttemptId);

            PrintSummaryOutcome(summary);
        }
        catch (Exception ex) when (ex is DomainException or ArgumentException)
        {
            ConsolePrompt.PrintError(ex.Message);
        }

        ConsolePrompt.Pause();
    }

    private async Task PrintAttemptOutcomeAsync(ActiveAttemptState state)
    {
        var attempts = await _studentTestService.GetStudentAttemptsAsync(state.StudentId);
        var match = attempts.FirstOrDefault(a => a.AttemptId == state.AttemptId);
        if (match is not null)
            PrintSummaryOutcome(match);
    }

    private async Task ShowAttemptHistoryAsync(User student)
    {
        ConsolePrompt.PrintHeader("MY ATTEMPT HISTORY");
        var attempts = await _studentTestService.GetStudentAttemptsAsync(student.Id);
        if (attempts.Count == 0)
        {
            ConsolePrompt.PrintInfo("You have not attempted any tests yet.");
            return;
        }

        for (var i = 0; i < attempts.Count; i++)
        {
            var a = attempts[i];
            var startedLocal = a.StartedAtUtc.ToLocalTime().ToString(DateTimeFormat, CultureInfo.InvariantCulture);
            var scoreText = a.Status == AttemptStatus.InProgress
                ? "In Progress"
                : $"{a.Score:0.##} / {a.TotalPoints:0.##}";

            Console.WriteLine($"{i + 1}. {a.TestTitle} | {a.Status} | Score: {scoreText} | Answered: {a.AnsweredCount}/{a.TotalQuestions} | Started: {startedLocal}");
        }
    }

    private static void PrintListings(IReadOnlyList<StudentTestListingItem> tests)
    {
        for (var i = 0; i < tests.Count; i++)
        {
            var t = tests[i];
            var startLocal = t.StartTimeUtc.ToLocalTime().ToString(DateTimeFormat, CultureInfo.InvariantCulture);
            var endLocal = t.EndTimeUtc.ToLocalTime().ToString(DateTimeFormat, CultureInfo.InvariantCulture);
            var attemptTag = t.AttemptStatus switch
            {
                null => "Not Started",
                AttemptStatus.InProgress => "In Progress",
                _ => $"{t.AttemptStatus} ({t.AttemptScore:0.##}/{t.TotalPoints:0.##})"
            };

            Console.WriteLine($"{i + 1}. [{t.Status}] {t.Title} | {t.QuestionCount} Qs ({t.TotalPoints:0.##} pts) | {t.DurationMinutes} min | {attemptTag}");
            Console.WriteLine($"   Window (local): {startLocal} to {endLocal}");
        }
    }

    private static void PrintQuestionScreen(
        StudentAttemptSession session,
        ActiveAttemptState state,
        QuestionScreenContext screen)
    {
        var question = session.Questions[screen.CurrentIndex];
        var selectedOptionId = state.Selections[question.Id];
        var answeredCount = state.Selections.Values.Count(id => id.HasValue);
        var totalQuestions = session.Questions.Count;

        var timeDisplay = screen.Remaining.TotalHours >= 1
            ? screen.Remaining.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)
            : screen.Remaining.ToString(@"mm\:ss", CultureInfo.InvariantCulture);

        ConsolePrompt.PrintHeader($"{session.TestTitle} | Q{screen.CurrentIndex + 1}/{totalQuestions} | Time Left: {timeDisplay} | Answered: {answeredCount}/{totalQuestions}");
        Console.WriteLine($"Topic: {question.TopicName} | Points: {question.Points:0.##}");
        Console.WriteLine();
        Console.WriteLine(question.QuestionText);
        Console.WriteLine();

        for (var i = 0; i < question.Options.Count; i++)
        {
            var opt = question.Options[i];
            var marker = selectedOptionId == opt.Id ? "[*]" : "[ ]";
            Console.WriteLine($"  {i + 1}. {marker} {opt.Text}");
        }

        Console.WriteLine();
        Console.WriteLine($"Options: [1-{question.Options.Count}] Select | [C] Clear | [P] Prev | [N] Next | [J] Jump | [S] Submit | [Q] Save & Exit");
    }

    private static void PrintSummaryOutcome(AttemptSummary summary)
    {
        if (summary.Status == AttemptStatus.AutoSubmitted)
            ConsolePrompt.PrintInfo($"Time expired — '{summary.TestTitle}' was automatically submitted.");
        else
            ConsolePrompt.PrintSuccess($"'{summary.TestTitle}' submitted!");

        ConsolePrompt.PrintSuccess($"Score: {summary.Score:0.##} / {summary.TotalPoints:0.##} (Answered {summary.AnsweredCount}/{summary.TotalQuestions})");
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

    private sealed record ActiveAttemptState(
        Guid AttemptId,
        Guid StudentId,
        Dictionary<Guid, Guid?> Selections);

    private sealed record QuestionScreenContext(int CurrentIndex, TimeSpan Remaining);
}