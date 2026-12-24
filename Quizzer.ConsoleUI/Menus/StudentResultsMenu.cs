using System.Globalization;
using Quizzer.ConsoleUI.Helpers;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.ConsoleUI.Menus;

public sealed class StudentResultsMenu
{
    private const string DateTimeFormat = "yyyy-MM-dd HH:mm";

    private readonly IResultService _resultService;
    private readonly IStudentTestService _studentTestService;

    public StudentResultsMenu(IResultService resultService, IStudentTestService studentTestService)
    {
        _resultService = resultService;
        _studentTestService = studentTestService;
    }

    public async Task ShowAsync(User student)
    {
        while (true)
        {
            ConsolePrompt.PrintHeader($"RESULTS & LEADERBOARD - {student.Name}");
            Console.WriteLine("1. View Detailed Attempt Result");
            Console.WriteLine("2. View Leaderboard (Completed Tests)");
            Console.WriteLine("0. Back");

            var choice = ConsolePrompt.ReadLine("Select an option");
            switch (choice)
            {
                case "1":
                    await RunSafeAsync(() => ViewAttemptResultFlowAsync(student));
                    break;
                case "2":
                    await RunSafeAsync(() => ViewLeaderboardFlowAsync(student));
                    break;
                case "0":
                    return;
                default:
                    ConsolePrompt.PrintError("Invalid option.");
                    break;
            }
        }
    }

    private async Task ViewAttemptResultFlowAsync(User student)
    {
        var attempts = await _studentTestService.GetStudentAttemptsAsync(student.Id);
        var finalized = attempts.Where(a => a.Status != AttemptStatus.InProgress).ToList();

        if (finalized.Count == 0)
        {
            ConsolePrompt.PrintInfo("You have no submitted attempts yet.");
            return;
        }

        ConsolePrompt.PrintHeader("SELECT AN ATTEMPT");
        for (var i = 0; i < finalized.Count; i++)
        {
            var a = finalized[i];
            Console.WriteLine($"{i + 1}. {a.TestTitle} | {a.Status} | {a.Score:0.##}/{a.TotalPoints:0.##}");
        }

        ConsolePrompt.PrintCancelHint();
        var index = ReadIndexInRange("Attempt number (0 to cancel)", 0, finalized.Count);
        if (index == 0)
            return;

        var result = await _resultService.GetStudentAttemptResultAsync(
            studentId: student.Id,
            attemptId: finalized[index - 1].AttemptId);

        PrintResultView(result);
    }

    private async Task ViewLeaderboardFlowAsync(User student)
    {
        var completedTests = await _resultService.GetCompletedTestsForLeaderboardAsync(student.Id);
        if (completedTests.Count == 0)
        {
            ConsolePrompt.PrintInfo("No completed tests have unlocked leaderboards yet.");
            return;
        }

        ConsolePrompt.PrintHeader("COMPLETED TESTS");
        for (var i = 0; i < completedTests.Count; i++)
        {
            var t = completedTests[i];
            var endLocal = t.EndTimeUtc.ToLocalTime().ToString(DateTimeFormat, CultureInfo.InvariantCulture);
            var myScore = t.StudentScore.HasValue
                ? $"Your score: {t.StudentScore:0.##}/{t.TotalPoints:0.##}"
                : "Not attempted";
            Console.WriteLine($"{i + 1}. {t.Title} | Ended: {endLocal} | {myScore}");
        }

        ConsolePrompt.PrintCancelHint();
        var index = ReadIndexInRange("Test number (0 to cancel)", 0, completedTests.Count);
        if (index == 0)
            return;

        var leaderboard = await _resultService.GetLeaderboardAsync(
            actorId: student.Id,
            testId: completedTests[index - 1].TestId);

        PrintLeaderboard(leaderboard, student.Id);
    }

    private static void PrintResultView(AttemptResultView result)
    {
        var s = result.Summary;
        ConsolePrompt.PrintHeader($"RESULT - {s.TestTitle}");
        Console.WriteLine($"Status: {s.Status} | Score: {s.Score:0.##} / {s.TotalPoints:0.##} ({result.Percentage:0.##}%)");
        Console.WriteLine($"Answered: {s.AnsweredCount}/{s.TotalQuestions} | Time Taken: {FormatDuration(result.TimeTaken)}");

        if (!result.AreAnswersRevealed || result.Review is null)
        {
            var unlockLocal = result.AnswersUnlockAtUtc.ToLocalTime().ToString(DateTimeFormat, CultureInfo.InvariantCulture);
            ConsolePrompt.PrintInfo($"Question review and topic accuracy unlock after the test closes ({unlockLocal} local).");
            return;
        }

        var review = result.Review;
        Console.WriteLine($"Outcomes: {review.CorrectCount} Correct | {review.IncorrectCount} Incorrect | {review.SkippedCount} Skipped");

        ConsolePrompt.PrintHeader("TOPIC ACCURACY");
        foreach (var topic in review.TopicBreakdown)
            Console.WriteLine($"- {topic.TopicName}: {topic.CorrectCount}/{topic.TotalResponses} ({topic.AccuracyPercentage:0.##}%) | Skipped: {topic.SkippedCount}");

        ConsolePrompt.PrintHeader("QUESTION REVIEW");
        for (var i = 0; i < review.Questions.Count; i++)
        {
            var q = review.Questions[i];
            var tag = q.Outcome switch
            {
                AnswerOutcome.Correct => "[CORRECT]",
                AnswerOutcome.Incorrect => "[WRONG]",
                _ => "[SKIPPED]"
            };

            Console.WriteLine($"{i + 1}. {tag} ({q.TopicName}, {q.PointsEarned:0.##}/{q.Points:0.##} pts) {q.QuestionText}");
            if (q.Outcome != AnswerOutcome.Skipped)
                Console.WriteLine($"   Your answer:    {q.SelectedOptionText}");
            if (q.Outcome != AnswerOutcome.Correct)
                Console.WriteLine($"   Correct answer: {q.CorrectOptionText}");
        }
    }

    private static void PrintLeaderboard(LeaderboardView leaderboard, Guid currentStudentId)
    {
        ConsolePrompt.PrintHeader($"LEADERBOARD - {leaderboard.TestTitle}");
        if (leaderboard.Entries.Count == 0)
        {
            ConsolePrompt.PrintInfo("No finalized attempts recorded for this test.");
            return;
        }

        foreach (var entry in leaderboard.Entries)
        {
            var marker = entry.StudentId == currentStudentId ? " <-- You" : string.Empty;
            Console.WriteLine(
                $"#{entry.Rank} | {entry.StudentName} | {entry.Score:0.##}/{entry.TotalPoints:0.##} ({entry.Percentage:0.##}%) | {FormatDuration(entry.TimeTaken)} | {entry.Status}{marker}");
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