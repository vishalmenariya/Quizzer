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
            ConsoleOutput.PrintHeader($"STUDENT TESTS - {student.Name}");
            Console.WriteLine("1. Browse Upcoming & Live Tests");
            Console.WriteLine("2. Start or Resume a Live Test");
            Console.WriteLine("3. View My Attempt History");
            Console.WriteLine("0. Back");

            var choice = ConsoleInput.ReadLine("Select an option");
            switch (choice)
            {
                case "1":
                    await MenuRunner.RunSafeAsync(() => ListAvailableTestsAsync(student));
                    break;
                case "2":
                    await StartOrResumeFlowAsync(student);
                    break;
                case "3":
                    await MenuRunner.RunSafeAsync(() => ShowAttemptHistoryAsync(student));
                    break;
                case "0":
                    return;
                default:
                    ConsoleOutput.PrintError("Invalid option.");
                    break;
            }
        }
    }

    private async Task ListAvailableTestsAsync(User student)
    {
        ConsoleOutput.PrintHeader("UPCOMING & LIVE TESTS");
        var tests = await _studentTestService.GetAvailableTestsAsync(student.Id);
        if (tests.Count == 0)
        {
            ConsoleOutput.PrintInfo("No upcoming or live tests are available right now.");
            return;
        }

        for (var i = 0; i < tests.Count; i++)
            PrintListingItem(tests[i], i + 1);
    }

    private async Task StartOrResumeFlowAsync(User student)
    {
        var tests = await MenuRunner.TryRunAsync<IReadOnlyList<StudentTestListingItem>>(async () =>
            await _studentTestService.GetAvailableTestsAsync(student.Id));
        if (tests is null)
            return;

        var liveTests = tests
            .Where(t => t.Status == TestStatus.Live && t.AttemptStatus is null or AttemptStatus.InProgress)
            .ToList();

        if (liveTests.Count == 0)
        {
            ConsoleOutput.PrintInfo("No live tests are open for you right now.");
            ConsoleOutput.Pause();
            return;
        }

        var selected = TrySelectLiveTest(liveTests);
        if (selected is null)
            return;

        var session = await MenuRunner.TryRunAsync<StudentAttemptSession>(async () =>
            await _studentTestService.StartOrResumeAttemptAsync(
                studentId: student.Id,
                testId: selected.TestId));
        if (session is null)
            return;

        if (session.Attempt.Status != AttemptStatus.InProgress)
        {
            ConsoleOutput.PrintInfo("Time expired since your last session. Your attempt was automatically submitted.");
            ConsoleOutput.PrintSuccess($"Final Score: {session.Attempt.Score:0.##} / {session.TotalPoints:0.##}");
            ConsoleOutput.Pause();
            return;
        }

        await RunAttemptLoopAsync(session, student);
    }

    private static StudentTestListingItem? TrySelectLiveTest(IReadOnlyList<StudentTestListingItem> liveTests)
    {
        ConsoleOutput.PrintFormHeader("SELECT A LIVE TEST");
        try
        {
            return ConsolePrompt.SelectOrCancel(liveTests, "Test", PrintListingItem);
        }
        catch (InputCancelledException)
        {
            ConsoleOutput.PrintInfo("Cancelled.");
            return null;
        }
    }

    private async Task RunAttemptLoopAsync(StudentAttemptSession session, User student)
    {
        var selections = session.Questions.ToDictionary(q => q.Id, q => q.SelectedOptionId);
        var state = new ActiveAttemptState(session.Attempt.Id, student.Id, selections);

        ConsoleOutput.PrintInfo("Timer runs continuously in real time. Answers save automatically when selected.");

        while (true)
        {
            var remaining = session.EffectiveDeadlineUtc - _clock.UtcNow;
            if (remaining < TimeSpan.Zero)
            {
                await AutoFinalizeAndPrintAsync(state);
                return;
            }

            PrintQuestionScreen(session, state, remaining);

            var rawAction = ConsoleInput.ReadLine("Action");
            if (await HandleAttemptActionAsync(session.Questions, state, rawAction) == AttemptLoopOutcome.Exit)
                return;
        }
    }

    private static void PrintQuestionScreen(
        StudentAttemptSession session,
        ActiveAttemptState state,
        TimeSpan remaining)
    {
        var question = session.Questions[state.CurrentIndex];
        var selectedOptionId = state.Selections[question.Id];
        var answeredCount = state.Selections.Values.Count(id => id.HasValue);
        var totalQuestions = session.Questions.Count;

        ConsoleOutput.PrintHeader(
            $"{session.TestTitle} | Q{state.CurrentIndex + 1}/{totalQuestions} | Time Left: {ConsoleFormat.FormatDuration(remaining)} | Answered: {answeredCount}/{totalQuestions}");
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

    private async Task<AttemptLoopOutcome> HandleAttemptActionAsync(
        IReadOnlyList<StudentQuestionView> questions,
        ActiveAttemptState state,
        string rawAction)
    {
        var question = questions[state.CurrentIndex];

        switch (rawAction.ToUpperInvariant())
        {
            case "Q":
                ConsoleOutput.PrintInfo("Progress saved. Your timer continues running until the deadline.");
                ConsoleOutput.Pause();
                return AttemptLoopOutcome.Exit;
            case "N":
                MoveToQuestion(state, state.CurrentIndex + 1, questions.Count, "You are on the last question.");
                return AttemptLoopOutcome.Continue;
            case "P":
                MoveToQuestion(state, state.CurrentIndex - 1, questions.Count, "You are on the first question.");
                return AttemptLoopOutcome.Continue;
            case "J":
                var target = TryReadJumpIndex(questions.Count);
                if (target.HasValue)
                    state.CurrentIndex = target.Value - 1;
                return AttemptLoopOutcome.Continue;
            case "C":
                return await TrySaveAnswerAsync(state, question.Id, null)
                    ? AttemptLoopOutcome.Exit
                    : AttemptLoopOutcome.Continue;
            case "S":
                var unanswered = questions.Count - state.Selections.Values.Count(id => id.HasValue);
                return await TryManualSubmitAsync(state, unanswered)
                    ? AttemptLoopOutcome.Exit
                    : AttemptLoopOutcome.Continue;
            default:
                return await HandleOptionInputAsync(questions, state, question, rawAction);
        }
    }

    private async Task<AttemptLoopOutcome> HandleOptionInputAsync(
        IReadOnlyList<StudentQuestionView> questions,
        ActiveAttemptState state,
        StudentQuestionView question,
        string rawAction)
    {
        if (!int.TryParse(rawAction, NumberStyles.Integer, CultureInfo.InvariantCulture, out var optionNum)
            || optionNum < 1 || optionNum > question.Options.Count)
        {
            ConsoleOutput.PrintError($"Invalid input. Enter 1-{question.Options.Count}, C, P, N, J, S, or Q.");
            return AttemptLoopOutcome.Continue;
        }

        var optionId = question.Options[optionNum - 1].Id;
        if (await TrySaveAnswerAsync(state, question.Id, optionId))
            return AttemptLoopOutcome.Exit;

        if (state.CurrentIndex < questions.Count - 1)
            state.CurrentIndex++;

        return AttemptLoopOutcome.Continue;
    }

    private static void MoveToQuestion(
        ActiveAttemptState state,
        int nextIndex,
        int questionCount,
        string boundaryMessage)
    {
        if (nextIndex >= 0 && nextIndex < questionCount)
            state.CurrentIndex = nextIndex;
        else
            ConsoleOutput.PrintInfo(boundaryMessage);
    }

    private static int? TryReadJumpIndex(int questionCount)
    {
        try
        {
            return ConsolePrompt.ReadIndexInRange(
                $"Jump to question (1-{questionCount}, or {ConsoleInput.CancelCommand})",
                1,
                questionCount);
        }
        catch (InputCancelledException)
        {
            ConsoleOutput.PrintInfo("Cancelled.");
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
            ConsoleOutput.PrintError(ex.Message);
            await PrintAttemptOutcomeAsync(state);
            ConsoleOutput.Pause();
            return true;
        }
        catch (Exception ex) when (ex is DomainException or ArgumentException)
        {
            ConsoleOutput.PrintError(ex.Message);
            return false;
        }
    }

    private async Task PrintAttemptOutcomeAsync(ActiveAttemptState state)
    {
        var attempts = await _studentTestService.GetStudentAttemptsAsync(state.StudentId);
        var match = attempts.FirstOrDefault(a => a.AttemptId == state.AttemptId);
        if (match is not null)
            PrintSummaryOutcome(match);
    }

    private async Task<bool> TryManualSubmitAsync(ActiveAttemptState state, int unansweredCount)
    {
        var warning = unansweredCount > 0
            ? $"You have {unansweredCount} unanswered question(s). Submit anyway?"
            : "Submit test now? You cannot change answers afterwards.";

        if (!ConfirmSubmit(warning))
            return false;

        await AutoFinalizeAndPrintAsync(state);
        return true;
    }

    private static bool ConfirmSubmit(string prompt)
    {
        try
        {
            return ConsolePrompt.ReadConfirmation(prompt);
        }
        catch (InputCancelledException)
        {
            return false;
        }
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
            ConsoleOutput.PrintError(ex.Message);
        }

        ConsoleOutput.Pause();
    }

    private static void PrintSummaryOutcome(AttemptSummary summary)
    {
        if (summary.Status == AttemptStatus.AutoSubmitted)
            ConsoleOutput.PrintInfo($"Time expired — '{summary.TestTitle}' was automatically submitted.");
        else
            ConsoleOutput.PrintSuccess($"'{summary.TestTitle}' submitted!");

        ConsoleOutput.PrintSuccess($"Score: {summary.Score:0.##} / {summary.TotalPoints:0.##} (Answered {summary.AnsweredCount}/{summary.TotalQuestions})");
    }

    private async Task ShowAttemptHistoryAsync(User student)
    {
        ConsoleOutput.PrintHeader("MY ATTEMPT HISTORY");
        var attempts = await _studentTestService.GetStudentAttemptsAsync(student.Id);
        if (attempts.Count == 0)
        {
            ConsoleOutput.PrintInfo("You have not attempted any tests yet.");
            return;
        }

        for (var i = 0; i < attempts.Count; i++)
        {
            var a = attempts[i];
            var startedLocal = ConsoleFormat.FormatLocalDateTime(a.StartedAtUtc);
            var scoreText = a.Status == AttemptStatus.InProgress
                ? "In Progress"
                : $"{a.Score:0.##} / {a.TotalPoints:0.##}";

            Console.WriteLine($"{i + 1}. {a.TestTitle} | {a.Status} | Score: {scoreText} | Answered: {a.AnsweredCount}/{a.TotalQuestions} | Started: {startedLocal}");
        }
    }

    private static void PrintListingItem(StudentTestListingItem test, int number)
    {
        var startLocal = ConsoleFormat.FormatLocalDateTime(test.StartTimeUtc);
        var endLocal = ConsoleFormat.FormatLocalDateTime(test.EndTimeUtc);
        var attemptTag = test.AttemptStatus switch
        {
            null => "Not Started",
            AttemptStatus.InProgress => "In Progress",
            _ => $"{test.AttemptStatus} ({test.AttemptScore:0.##}/{test.TotalPoints:0.##})"
        };

        Console.WriteLine($"{number}. [{test.Status}] {test.Title} | {test.QuestionCount} Qs ({test.TotalPoints:0.##} pts) | {test.DurationMinutes} min | {attemptTag}");
        Console.WriteLine($"   Window (local): {startLocal} to {endLocal}");
    }

    private enum AttemptLoopOutcome
    {
        Continue,
        Exit
    }

    private sealed class ActiveAttemptState
    {
        public Guid AttemptId { get; }
        public Guid StudentId { get; }
        public Dictionary<Guid, Guid?> Selections { get; }
        public int CurrentIndex { get; set; }

        public ActiveAttemptState(Guid attemptId, Guid studentId, Dictionary<Guid, Guid?> selections)
        {
            AttemptId = attemptId;
            StudentId = studentId;
            Selections = selections;
        }
    }
}