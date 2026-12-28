using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Services;

internal static class ResultAnalytics
{
    public static AttemptSummary BuildAttemptSummary(TestAttempt attempt, Test test)
    {
        var answeredCount = attempt.Answers.Count(a => a.SelectedOptionId.HasValue);

        return new AttemptSummary(
            attempt.Id,
            test.Id,
            test.Title,
            attempt.Status,
            attempt.Score,
            test.GetTotalPoints(),
            attempt.StartedAtUtc,
            attempt.SubmittedAtUtc,
            answeredCount,
            test.Questions.Count);
    }

    public static AttemptReviewDetails BuildAttemptReview(Test test, TestAttempt attempt)
    {
        var selectedByQuestion = attempt.Answers.ToDictionary(a => a.QuestionId, a => a.SelectedOptionId);
        var reviews = new List<QuestionResultItem>(test.Questions.Count);
        var statsByQuestion = new Dictionary<Guid, QuestionTallies>();

        foreach (var question in test.Questions.OrderBy(q => q.Id))
        {
            var (item, tally) = MapQuestionResult(question, selectedByQuestion.GetValueOrDefault(question.Id));
            reviews.Add(item);
            statsByQuestion[question.Id] = tally;
        }

        var topicBreakdown = BuildTopicAccuracies(test, statsByQuestion, finalizedAttemptCount: 1);

        return new AttemptReviewDetails(
            reviews.Count(r => r.Outcome == AnswerOutcome.Correct),
            reviews.Count(r => r.Outcome == AnswerOutcome.Incorrect),
            reviews.Count(r => r.Outcome == AnswerOutcome.Skipped),
            topicBreakdown,
            reviews);
    }

    private static (QuestionResultItem Item, QuestionTallies Tally) MapQuestionResult(
        Question question,
        Guid? selectedOptionId)
    {
        var selectedOption = selectedOptionId.HasValue
            ? question.Options.FirstOrDefault(o => o.Id == selectedOptionId.Value)
            : null;
        var correctOption = question.Options.FirstOrDefault(o => o.IsCorrect);

        var outcome = selectedOption switch
        {
            null => AnswerOutcome.Skipped,
            { IsCorrect: true } => AnswerOutcome.Correct,
            _ => AnswerOutcome.Incorrect
        };

        var pointsEarned = outcome == AnswerOutcome.Correct ? question.Points : 0m;
        var item = new QuestionResultItem(
            question.Id,
            question.Topic?.Name ?? "General",
            question.QuestionText,
            question.Points,
            pointsEarned,
            selectedOption?.OptionText,
            correctOption?.OptionText ?? string.Empty,
            outcome);

        var tally = new QuestionTallies(
            CorrectCount: outcome == AnswerOutcome.Correct ? 1 : 0,
            SkippedCount: outcome == AnswerOutcome.Skipped ? 1 : 0);

        return (item, tally);
    }

    public static IReadOnlyList<LeaderboardEntry> BuildLeaderboardEntries(
        IReadOnlyList<TestAttempt> attempts,
        decimal totalPoints)
    {
        var finalized = attempts
            .Where(a => a.Status != AttemptStatus.InProgress)
            .OrderByDescending(a => a.Score)
            .ThenBy(a => a.SubmittedAtUtc ?? DateTime.MaxValue)
            .ToList();

        var entries = new List<LeaderboardEntry>(finalized.Count);
        for (var i = 0; i < finalized.Count; i++)
        {
            var current = finalized[i];
            var isTie = i > 0
                && current.Score == finalized[i - 1].Score
                && current.SubmittedAtUtc == finalized[i - 1].SubmittedAtUtc;

            var rank = isTie ? entries[i - 1].Rank : i + 1;
            entries.Add(new LeaderboardEntry(
                rank,
                current.StudentId,
                current.Student?.Name ?? "Unknown Student",
                current.Score,
                totalPoints,
                CalculatePercentage(current.Score, totalPoints),
                current.Status,
                CalculateTimeTaken(current),
                current.SubmittedAtUtc!.Value));
        }

        return entries;
    }

    public static TestScoreStats? BuildScoreStats(
        IReadOnlyList<TestAttempt> finalized,
        decimal totalPoints)
    {
        if (finalized.Count == 0)
            return null;

        var averageScore = Math.Round(finalized.Average(a => a.Score), 2, MidpointRounding.AwayFromZero);
        var averageTicks = (long)finalized.Average(a => CalculateTimeTaken(a).Ticks);

        return new TestScoreStats(
            averageScore,
            CalculatePercentage(averageScore, totalPoints),
            finalized.Max(a => a.Score),
            finalized.Min(a => a.Score),
            TimeSpan.FromTicks(averageTicks));
    }

    public static Dictionary<Guid, QuestionTallies> AggregateQuestionStats(
        Test test,
        IReadOnlyList<TestAttempt> finalized)
    {
        var correctOptionByQuestion = test.Questions
            .ToDictionary(
                q => q.Id,
                q => q.Options.FirstOrDefault(o => o.IsCorrect)?.Id);

        var tallies = test.Questions.ToDictionary(q => q.Id, _ => new QuestionTallies(0, 0));

        foreach (var attempt in finalized)
        {
            var selectedByQuestion = attempt.Answers.ToDictionary(a => a.QuestionId, a => a.SelectedOptionId);
            foreach (var question in test.Questions)
            {
                var current = tallies[question.Id];
                var selectedId = selectedByQuestion.GetValueOrDefault(question.Id);

                if (!selectedId.HasValue)
                    tallies[question.Id] = current with { SkippedCount = current.SkippedCount + 1 };
                else if (correctOptionByQuestion[question.Id] == selectedId.Value)
                    tallies[question.Id] = current with { CorrectCount = current.CorrectCount + 1 };
            }
        }

        return tallies;
    }

    public static IReadOnlyList<TopicAccuracyItem> BuildTopicAccuracies(
        Test test,
        IReadOnlyDictionary<Guid, QuestionTallies> statsByQuestion,
        int finalizedAttemptCount)
    {
        return test.Questions
            .GroupBy(q => q.TopicId)
            .Select(group =>
            {
                var questionCount = group.Count();
                var totalResponses = questionCount * finalizedAttemptCount;
                var correctCount = group.Sum(q => statsByQuestion[q.Id].CorrectCount);
                var skippedCount = group.Sum(q => statsByQuestion[q.Id].SkippedCount);
                var topicName = group.First().Topic?.Name ?? "General";

                return new TopicAccuracyItem(
                    group.Key,
                    topicName,
                    questionCount,
                    totalResponses,
                    correctCount,
                    skippedCount,
                    CalculatePercentage(correctCount, totalResponses));
            })
            .OrderBy(t => t.AccuracyPercentage)
            .ThenBy(t => t.TopicName)
            .ToList();
    }

    public static IReadOnlyList<QuestionAccuracyItem> BuildQuestionAccuracies(
        Test test,
        IReadOnlyDictionary<Guid, QuestionTallies> statsByQuestion,
        int finalizedAttemptCount)
    {
        return test.Questions
            .Select(q =>
            {
                var tally = statsByQuestion[q.Id];
                return new QuestionAccuracyItem(
                    q.Id,
                    q.Topic?.Name ?? "General",
                    q.QuestionText,
                    q.Points,
                    finalizedAttemptCount,
                    tally.CorrectCount,
                    tally.SkippedCount,
                    CalculatePercentage(tally.CorrectCount, finalizedAttemptCount));
            })
            .OrderBy(q => q.AccuracyPercentage)
            .ThenBy(q => q.QuestionText)
            .ToList();
    }

    public static TimeSpan CalculateTimeTaken(TestAttempt attempt)
    {
        var endUtc = attempt.SubmittedAtUtc ?? attempt.StartedAtUtc;
        return endUtc >= attempt.StartedAtUtc ? endUtc - attempt.StartedAtUtc : TimeSpan.Zero;
    }

    public static decimal CalculatePercentage(decimal value, decimal total)
    {
        if (total <= 0m)
            return 0m;

        return Math.Round((value / total) * 100m, 2, MidpointRounding.AwayFromZero);
    }

    internal readonly record struct QuestionTallies(int CorrectCount, int SkippedCount);
}