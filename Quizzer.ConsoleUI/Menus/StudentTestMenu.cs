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
            .Where(test => test.Status == TestStatus.Live && test.AttemptStatus is null or AttemptStatus.InProgress)
            .ToList();

        if (liveTests.Count == 0)
        {
            ConsoleOutput.PrintInfo("No live tests are open for you right now.");
            ConsoleOutput.Pause();
            return;
        }

        var selectedTest = TrySelectLiveTest(liveTests);
        if (selectedTest is null)
            return;

        var session = await MenuRunner.TryRunAsync<StudentAttemptSession>(async () =>
            await _studentTestService.StartOrResumeAttemptAsync(
                studentId: student.Id,
                testId: selectedTest.TestId));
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
        var selectionsByQuestionId = session.Questions.ToDictionary(
            question => question.Id,
            question => question.SelectedOptionId);
        var state = new ActiveAttemptState(session.Attempt.Id, student.Id, selectionsByQuestionId);

        ConsoleOutput.PrintInfo("Timer runs continuously in real time. Answers save automatically when selected.");

        while (true)
        {
            var remainingTime = session.EffectiveDeadlineUtc - _clock.UtcNow;
            if (remainingTime < TimeSpan.Zero)
            {
                await AutoFinalizeAndPrintAsync(state);
                return;
            }

            PrintQuestionScreen(session, state, remainingTime);

            var actionInput = ConsoleInput.ReadLine("Action");
            if (await HandleAttemptActionAsync(session.Questions, state, actionInput) == AttemptLoopOutcome.Exit)
                return;
        }
    }

    private static void PrintQuestionScreen(
        StudentAttemptSession session,
        ActiveAttemptState state,
        TimeSpan remainingTime)
    {
        var question = session.Questions[state.CurrentIndex];
        var selectedOptionId = state.Selections[question.Id];
        var answeredCount = state.Selections.Values.Count(optionId => optionId.HasValue);
        var totalQuestions = session.Questions.Count;

        ConsoleOutput.PrintHeader(
            $"{session.TestTitle} | Q{state.CurrentIndex + 1}/{totalQuestions} | Time Left: {ConsoleFormat.FormatDuration(remainingTime)} | Answered: {answeredCount}/{totalQuestions}");
        Console.WriteLine($"Topic: {question.TopicName} | Points: {question.Points:0.##}");
        Console.WriteLine();
        Console.WriteLine(question.QuestionText);
        Console.WriteLine();

        for (var i = 0; i < question.Options.Count; i++)
        {
            var option = question.Options[i];
            var selectionMarker = selectedOptionId == option.Id ? "[*]" : "[ ]";
            Console.WriteLine($"  {i + 1}. {selectionMarker} {option.Text}");
        }

        Console.WriteLine();
        Console.WriteLine($"Options: [1-{question.Options.Count}] Select | [C] Clear | [P] Prev | [N] Next | [J] Jump | [S] Submit | [Q] Save & Exit");
    }

    private async Task<AttemptLoopOutcome> HandleAttemptActionAsync(
        IReadOnlyList<StudentQuestionView> questions,
        ActiveAttemptState state,
        string actionInput)
    {
        var question = questions[state.CurrentIndex];

        switch (actionInput.ToUpperInvariant())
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
                var targetQuestionNumber = TryReadJumpIndex(questions.Count);
                if (targetQuestionNumber.HasValue)
                    state.CurrentIndex = targetQuestionNumber.Value - 1;
                return AttemptLoopOutcome.Continue;
            case "C":
                return await TrySaveAnswerAsync(state, question.Id, null)
                    ? AttemptLoopOutcome.Exit
                    : AttemptLoopOutcome.Continue;
            case "S":
                var unansweredCount = questions.Count - state.Selections.Values.Count(optionId => optionId.HasValue);
                return await TryManualSubmitAsync(state, unansweredCount)
                    ? AttemptLoopOutcome.Exit
                    : AttemptLoopOutcome.Continue;
            default:
                return await HandleOptionInputAsync(questions, state, question, actionInput);
        }
    }

    private async Task<AttemptLoopOutcome> HandleOptionInputAsync(
        IReadOnlyList<StudentQuestionView> questions,
        ActiveAttemptState state,
        StudentQuestionView question,
        string actionInput)
    {
        if (!int.TryParse(actionInput, NumberStyles.Integer, CultureInfo.InvariantCulture, out var optionNumber)
            || optionNumber < 1 || optionNumber > question.Options.Count)
        {
            ConsoleOutput.PrintError($"Invalid input. Enter 1-{question.Options.Count}, C, P, N, J, S, or Q.");
            return AttemptLoopOutcome.Continue;
        }

        var selectedOptionId = question.Options[optionNumber - 1].Id;
        if (await TrySaveAnswerAsync(state, question.Id, selectedOptionId))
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
        var matchingAttempt = attempts.FirstOrDefault(attempt => attempt.AttemptId == state.AttemptId);
        if (matchingAttempt is not null)
            PrintSummaryOutcome(matchingAttempt);
    }

    private async Task<bool> TryManualSubmitAsync(ActiveAttemptState state, int unansweredCount)
    {
        var warningMessage = unansweredCount > 0
            ? $"You have {unansweredCount} unanswered question(s). Submit anyway?"
            : "Submit test now? You cannot change answers afterwards.";

        if (!ConfirmSubmit(warningMessage))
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
            var attempt = attempts[i];
            var startedAtLocal = ConsoleFormat.FormatLocalDateTime(attempt.StartedAtUtc);
            var scoreText = attempt.Status == AttemptStatus.InProgress
                ? "In Progress"
                : $"{attempt.Score:0.##} / {attempt.TotalPoints:0.##}";

            Console.WriteLine(
                $"{i + 1}. {attempt.TestTitle} | {attempt.Status} | Score: {scoreText} | Answered: {attempt.AnsweredCount}/{attempt.TotalQuestions} | Started: {startedAtLocal}");
        }
    }

    private static void PrintListingItem(StudentTestListingItem test, int number)
    {
        var startTimeLocal = ConsoleFormat.FormatLocalDateTime(test.StartTimeUtc);
        var endTimeLocal = ConsoleFormat.FormatLocalDateTime(test.EndTimeUtc);
        var attemptTag = test.AttemptStatus switch
        {
            null => "Not Started",
            AttemptStatus.InProgress => "In Progress",
            _ => $"{test.AttemptStatus} ({test.AttemptScore:0.##}/{test.TotalPoints:0.##})"
        };

        Console.WriteLine($"{number}. [{test.Status}] {test.Title} | {test.QuestionCount} Qs ({test.TotalPoints:0.##} pts) | {test.DurationMinutes} min | {attemptTag}");
        Console.WriteLine($"   Window (local): {startTimeLocal} to {endTimeLocal}");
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