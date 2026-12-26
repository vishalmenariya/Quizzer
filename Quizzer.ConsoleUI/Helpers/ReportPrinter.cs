using System.Globalization;
using Quizzer.Core.ValueObjects;

namespace Quizzer.ConsoleUI.Helpers;

public static class ReportPrinter
{
    public static string FormatDuration(TimeSpan duration)
    {
        return duration.TotalHours >= 1
            ? duration.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)
            : duration.ToString(@"mm\:ss", CultureInfo.InvariantCulture);
    }

    public static void PrintReport(TeacherTestReport report)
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

    public static void PrintLeaderboard(LeaderboardView leaderboard, Guid? currentStudentId = null)
    {
        ConsolePrompt.PrintHeader($"LEADERBOARD - {leaderboard.TestTitle} ({leaderboard.Status})");
        if (leaderboard.Entries.Count == 0)
        {
            ConsolePrompt.PrintInfo("No finalized attempts recorded for this test.");
            return;
        }

        foreach (var entry in leaderboard.Entries)
        {
            var marker = currentStudentId.HasValue && entry.StudentId == currentStudentId.Value
                ? " <-- You"
                : string.Empty;
            Console.WriteLine(
                $"#{entry.Rank} | {entry.StudentName} | {entry.Score:0.##}/{entry.TotalPoints:0.##} ({entry.Percentage:0.##}%) | {FormatDuration(entry.TimeTaken)} | {entry.Status}{marker}");
        }
    }
}