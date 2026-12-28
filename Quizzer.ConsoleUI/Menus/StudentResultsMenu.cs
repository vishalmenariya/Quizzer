using Quizzer.ConsoleUI.Helpers;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.ConsoleUI.Menus;

public sealed class StudentResultsMenu
{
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
            ConsoleOutput.PrintHeader($"RESULTS & LEADERBOARD - {student.Name}");
            Console.WriteLine("1. View Detailed Attempt Result");
            Console.WriteLine("2. View Leaderboard (Completed Tests)");
            Console.WriteLine("0. Back");

            var choice = ConsoleInput.ReadLine("Select an option");
            switch (choice)
            {
                case "1":
                    await MenuRunner.RunSafeAsync(() => ViewAttemptResultFlowAsync(student));
                    break;
                case "2":
                    await MenuRunner.RunSafeAsync(() => ViewLeaderboardFlowAsync(student));
                    break;
                case "0":
                    return;
                default:
                    ConsoleOutput.PrintError("Invalid option.");
                    break;
            }
        }
    }

    private async Task ViewAttemptResultFlowAsync(User student)
    {
        var attempts = await _studentTestService.GetStudentAttemptsAsync(student.Id);
        var finalizedAttempts = attempts.Where(attempt => attempt.Status != AttemptStatus.InProgress).ToList();

        if (finalizedAttempts.Count == 0)
        {
            ConsoleOutput.PrintInfo("You have no submitted attempts yet.");
            return;
        }

        ConsoleOutput.PrintFormHeader("SELECT AN ATTEMPT");
        var selectedAttempt = ConsolePrompt.SelectOrCancel(
            finalizedAttempts,
            "Attempt",
            (attempt, rowNumber) => Console.WriteLine(
                $"{rowNumber}. {attempt.TestTitle} | {attempt.Status} | {attempt.Score:0.##}/{attempt.TotalPoints:0.##}"));
        if (selectedAttempt is null)
            return;

        var result = await _resultService.GetStudentAttemptResultAsync(
            studentId: student.Id,
            attemptId: selectedAttempt.AttemptId);

        PrintResultView(result);
    }

    private static void PrintResultView(AttemptResultView result)
    {
        var summary = result.Summary;
        ConsoleOutput.PrintHeader($"RESULT - {summary.TestTitle}");
        Console.WriteLine($"Status: {summary.Status} | Score: {summary.Score:0.##} / {summary.TotalPoints:0.##} ({result.Percentage:0.##}%)");
        Console.WriteLine($"Answered: {summary.AnsweredCount}/{summary.TotalQuestions} | Time Taken: {ConsoleFormat.FormatDuration(result.TimeTaken)}");

        if (!result.AreAnswersRevealed || result.Review is null)
        {
            var unlockTimeLocal = ConsoleFormat.FormatLocalDateTime(result.AnswersUnlockAtUtc);
            ConsoleOutput.PrintInfo($"Question review and topic accuracy unlock after the test closes ({unlockTimeLocal} local).");
            return;
        }

        var review = result.Review;
        Console.WriteLine($"Outcomes: {review.CorrectCount} Correct | {review.IncorrectCount} Incorrect | {review.SkippedCount} Skipped");
        PrintTopicBreakdown(review.TopicBreakdown);
        PrintQuestionReview(review.Questions);
    }

    private static void PrintTopicBreakdown(IReadOnlyList<TopicAccuracyItem> topics)
    {
        ConsoleOutput.PrintHeader("TOPIC ACCURACY");
        foreach (var topic in topics)
            Console.WriteLine($"- {topic.TopicName}: {topic.CorrectCount}/{topic.TotalResponses} ({topic.AccuracyPercentage:0.##}%) | Skipped: {topic.SkippedCount}");
    }

    private static void PrintQuestionReview(IReadOnlyList<QuestionResultItem> questions)
    {
        ConsoleOutput.PrintHeader("QUESTION REVIEW");
        for (var i = 0; i < questions.Count; i++)
        {
            var questionResult = questions[i];
            var outcomeTag = questionResult.Outcome switch
            {
                AnswerOutcome.Correct => "[CORRECT]",
                AnswerOutcome.Incorrect => "[WRONG]",
                _ => "[SKIPPED]"
            };

            Console.WriteLine(
                $"{i + 1}. {outcomeTag} ({questionResult.TopicName}, {questionResult.PointsEarned:0.##}/{questionResult.Points:0.##} pts) {questionResult.QuestionText}");
            if (questionResult.Outcome != AnswerOutcome.Skipped)
                Console.WriteLine($"   Your answer:    {questionResult.SelectedOptionText}");
            if (questionResult.Outcome != AnswerOutcome.Correct)
                Console.WriteLine($"   Correct answer: {questionResult.CorrectOptionText}");
        }
    }

    private async Task ViewLeaderboardFlowAsync(User student)
    {
        var completedTests = await _resultService.GetCompletedTestsForLeaderboardAsync(student.Id);
        if (completedTests.Count == 0)
        {
            ConsoleOutput.PrintInfo("No completed tests have unlocked leaderboards yet.");
            return;
        }

        ConsoleOutput.PrintFormHeader("COMPLETED TESTS");
        var selectedTest = ConsolePrompt.SelectOrCancel(completedTests, "Test", PrintCompletedTestRow);
        if (selectedTest is null)
            return;

        var leaderboard = await _resultService.GetLeaderboardAsync(
            actorId: student.Id,
            testId: selectedTest.TestId);

        ReportPrinter.PrintLeaderboard(leaderboard, student.Id);
    }

    private static void PrintCompletedTestRow(CompletedTestListingItem test, int number)
    {
        var endTimeLocal = ConsoleFormat.FormatLocalDateTime(test.EndTimeUtc);
        var scoreSummary = test.StudentScore.HasValue
            ? $"Your score: {test.StudentScore:0.##}/{test.TotalPoints:0.##}"
            : "Not attempted";
        Console.WriteLine($"{number}. {test.Title} | Ended: {endTimeLocal} | {scoreSummary}");
    }
}