using Quizzer.Core.ValueObjects;

namespace Quizzer.ConsoleUI.Helpers;

public static class ReportPrinter
{
    private const int MaxQuestionPreviewLength = 65;

    public static void PrintReport(TeacherTestReport report)
    {
        ConsoleOutput.PrintHeader($"REPORT - {report.TestTitle} ({report.Status})");
        Console.WriteLine($"Questions: {report.QuestionCount} | Total Points: {report.TotalPoints:0.##}");
        Console.WriteLine(
            $"Attempts: {report.Counts.TotalAttempts} total ({report.Counts.SubmittedCount} Submitted, {report.Counts.AutoSubmittedCount} AutoSubmitted, {report.Counts.InProgressCount} InProgress)");

        if (report.ScoreStats is null)
        {
            ConsoleOutput.PrintInfo("No finalized attempts yet to calculate score statistics or accuracy.");
            return;
        }

        var scoreStats = report.ScoreStats;
        Console.WriteLine(
            $"Scores: Avg {scoreStats.AverageScore:0.##}/{report.TotalPoints:0.##} ({scoreStats.AveragePercentage:0.##}%) | High {scoreStats.HighestScore:0.##} | Low {scoreStats.LowestScore:0.##} | Avg Time {ConsoleFormat.FormatDuration(scoreStats.AverageTimeTaken)}");

        PrintTopicAccuracies(report.TopicAccuracies);
        PrintQuestionAccuracies(report.QuestionAccuracies);
    }

    private static void PrintTopicAccuracies(IReadOnlyList<TopicAccuracyItem> topics)
    {
        ConsoleOutput.PrintHeader("TOPIC ACCURACY (Weakest First)");
        foreach (var topic in topics)
        {
            Console.WriteLine(
                $"- {topic.TopicName}: {topic.CorrectCount}/{topic.TotalResponses} ({topic.AccuracyPercentage:0.##}%) | {topic.QuestionCount} Qs | Skipped: {topic.SkippedCount}");
        }
    }

    private static void PrintQuestionAccuracies(IReadOnlyList<QuestionAccuracyItem> questions)
    {
        ConsoleOutput.PrintHeader("QUESTION ACCURACY (Hardest First)");
        for (var i = 0; i < questions.Count; i++)
        {
            var question = questions[i];
            var questionPreview = ConsoleFormat.Truncate(question.QuestionText, MaxQuestionPreviewLength);
            Console.WriteLine(
                $"{i + 1}. [{question.AccuracyPercentage:0.##}%] ({question.TopicName}) {question.CorrectCount}/{question.TotalResponses} right, {question.SkippedCount} skipped — {questionPreview}");
        }
    }

    public static void PrintLeaderboard(LeaderboardView leaderboard, Guid? currentStudentId = null)
    {
        ConsoleOutput.PrintHeader($"LEADERBOARD - {leaderboard.TestTitle} ({leaderboard.Status})");
        if (leaderboard.Entries.Count == 0)
        {
            ConsoleOutput.PrintInfo("No finalized attempts recorded for this test.");
            return;
        }

        foreach (var entry in leaderboard.Entries)
        {
            var currentUserMarker = currentStudentId.HasValue && entry.StudentId == currentStudentId.Value
                ? " <-- You"
                : string.Empty;
            Console.WriteLine(
                $"#{entry.Rank} | {entry.StudentName} | {entry.Score:0.##}/{entry.TotalPoints:0.##} ({entry.Percentage:0.##}%) | {ConsoleFormat.FormatDuration(entry.TimeTaken)} | {entry.Status}{currentUserMarker}");
        }
    }
}