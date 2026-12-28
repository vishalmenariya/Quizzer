using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Services;

internal static class ResultAnalytics
{
    public static AttemptSummary BuildAttemptSummary(TestAttempt attempt, Test test)
    {
        var answeredCount = attempt.Answers.Count(answer => answer.SelectedOptionId.HasValue);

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
        var selectedOptionByQuestionId = attempt.Answers
            .ToDictionary(answer => answer.QuestionId, answer => answer.SelectedOptionId);
        var questionResults = new List<QuestionResultItem>(test.Questions.Count);
        var talliesByQuestionId = new Dictionary<Guid, QuestionTallies>();

        foreach (var question in test.Questions.OrderBy(question => question.Id))
        {
            var (questionResult, questionTally) = MapQuestionResult(
                question,
                selectedOptionByQuestionId.GetValueOrDefault(question.Id));
            questionResults.Add(questionResult);
            talliesByQuestionId[question.Id] = questionTally;
        }

        var topicBreakdown = BuildTopicAccuracies(test, talliesByQuestionId, finalizedAttemptCount: 1);

        return new AttemptReviewDetails(
            questionResults.Count(result => result.Outcome == AnswerOutcome.Correct),
            questionResults.Count(result => result.Outcome == AnswerOutcome.Incorrect),
            questionResults.Count(result => result.Outcome == AnswerOutcome.Skipped),
            topicBreakdown,
            questionResults);
    }

    private static (QuestionResultItem Item, QuestionTallies Tally) MapQuestionResult(
        Question question,
        Guid? selectedOptionId)
    {
        var selectedOption = selectedOptionId.HasValue
            ? question.Options.FirstOrDefault(option => option.Id == selectedOptionId.Value)
            : null;
        var correctOption = question.Options.FirstOrDefault(option => option.IsCorrect);

        var outcome = selectedOption switch
        {
            null => AnswerOutcome.Skipped,
            { IsCorrect: true } => AnswerOutcome.Correct,
            _ => AnswerOutcome.Incorrect
        };

        var pointsEarned = outcome == AnswerOutcome.Correct ? question.Points : 0m;
        var questionResult = new QuestionResultItem(
            question.Id,
            question.Topic?.Name ?? "General",
            question.QuestionText,
            question.Points,
            pointsEarned,
            selectedOption?.OptionText,
            correctOption?.OptionText ?? string.Empty,
            outcome);

        var questionTally = new QuestionTallies(
            CorrectCount: outcome == AnswerOutcome.Correct ? 1 : 0,
            SkippedCount: outcome == AnswerOutcome.Skipped ? 1 : 0);

        return (questionResult, questionTally);
    }

    public static IReadOnlyList<LeaderboardEntry> BuildLeaderboardEntries(
        IReadOnlyList<TestAttempt> attempts,
        decimal totalPoints)
    {
        var finalizedAttempts = attempts
            .Where(attempt => attempt.Status != AttemptStatus.InProgress)
            .OrderByDescending(attempt => attempt.Score)
            .ThenBy(attempt => attempt.SubmittedAtUtc ?? DateTime.MaxValue)
            .ToList();

        var leaderboardEntries = new List<LeaderboardEntry>(finalizedAttempts.Count);
        for (var i = 0; i < finalizedAttempts.Count; i++)
        {
            var currentAttempt = finalizedAttempts[i];
            var isTie = i > 0
                && currentAttempt.Score == finalizedAttempts[i - 1].Score
                && currentAttempt.SubmittedAtUtc == finalizedAttempts[i - 1].SubmittedAtUtc;

            var rank = isTie ? leaderboardEntries[i - 1].Rank : i + 1;
            leaderboardEntries.Add(new LeaderboardEntry(
                rank,
                currentAttempt.StudentId,
                currentAttempt.Student?.Name ?? "Unknown Student",
                currentAttempt.Score,
                totalPoints,
                CalculatePercentage(currentAttempt.Score, totalPoints),
                currentAttempt.Status,
                CalculateTimeTaken(currentAttempt),
                currentAttempt.SubmittedAtUtc!.Value));
        }

        return leaderboardEntries;
    }

    public static TestScoreStats? BuildScoreStats(
        IReadOnlyList<TestAttempt> finalizedAttempts,
        decimal totalPoints)
    {
        if (finalizedAttempts.Count == 0)
            return null;

        var averageScore = Math.Round(
            finalizedAttempts.Average(attempt => attempt.Score),
            2,
            MidpointRounding.AwayFromZero);
        var averageTicks = (long)finalizedAttempts.Average(attempt => CalculateTimeTaken(attempt).Ticks);

        return new TestScoreStats(
            averageScore,
            CalculatePercentage(averageScore, totalPoints),
            finalizedAttempts.Max(attempt => attempt.Score),
            finalizedAttempts.Min(attempt => attempt.Score),
            TimeSpan.FromTicks(averageTicks));
    }

    public static Dictionary<Guid, QuestionTallies> AggregateQuestionStats(
        Test test,
        IReadOnlyList<TestAttempt> finalizedAttempts)
    {
        var correctOptionIdByQuestionId = test.Questions
            .ToDictionary(
                question => question.Id,
                question => question.Options.FirstOrDefault(option => option.IsCorrect)?.Id);

        var talliesByQuestionId = test.Questions
            .ToDictionary(question => question.Id, _ => new QuestionTallies(0, 0));

        foreach (var attempt in finalizedAttempts)
        {
            var selectedOptionByQuestionId = attempt.Answers
                .ToDictionary(answer => answer.QuestionId, answer => answer.SelectedOptionId);

            foreach (var question in test.Questions)
            {
                var currentTally = talliesByQuestionId[question.Id];
                var selectedOptionId = selectedOptionByQuestionId.GetValueOrDefault(question.Id);

                if (!selectedOptionId.HasValue)
                    talliesByQuestionId[question.Id] = currentTally with { SkippedCount = currentTally.SkippedCount + 1 };
                else if (correctOptionIdByQuestionId[question.Id] == selectedOptionId.Value)
                    talliesByQuestionId[question.Id] = currentTally with { CorrectCount = currentTally.CorrectCount + 1 };
            }
        }

        return talliesByQuestionId;
    }

    public static IReadOnlyList<TopicAccuracyItem> BuildTopicAccuracies(
        Test test,
        IReadOnlyDictionary<Guid, QuestionTallies> talliesByQuestionId,
        int finalizedAttemptCount)
    {
        return test.Questions
            .GroupBy(question => question.TopicId)
            .Select(topicQuestions =>
            {
                var questionCount = topicQuestions.Count();
                var totalResponses = questionCount * finalizedAttemptCount;
                var correctCount = topicQuestions.Sum(question => talliesByQuestionId[question.Id].CorrectCount);
                var skippedCount = topicQuestions.Sum(question => talliesByQuestionId[question.Id].SkippedCount);
                var topicName = topicQuestions.First().Topic?.Name ?? "General";

                return new TopicAccuracyItem(
                    topicQuestions.Key,
                    topicName,
                    questionCount,
                    totalResponses,
                    correctCount,
                    skippedCount,
                    CalculatePercentage(correctCount, totalResponses));
            })
            .OrderBy(topicAccuracy => topicAccuracy.AccuracyPercentage)
            .ThenBy(topicAccuracy => topicAccuracy.TopicName)
            .ToList();
    }

    public static IReadOnlyList<QuestionAccuracyItem> BuildQuestionAccuracies(
        Test test,
        IReadOnlyDictionary<Guid, QuestionTallies> talliesByQuestionId,
        int finalizedAttemptCount)
    {
        return test.Questions
            .Select(question =>
            {
                var questionTally = talliesByQuestionId[question.Id];
                return new QuestionAccuracyItem(
                    question.Id,
                    question.Topic?.Name ?? "General",
                    question.QuestionText,
                    question.Points,
                    finalizedAttemptCount,
                    questionTally.CorrectCount,
                    questionTally.SkippedCount,
                    CalculatePercentage(questionTally.CorrectCount, finalizedAttemptCount));
            })
            .OrderBy(questionAccuracy => questionAccuracy.AccuracyPercentage)
            .ThenBy(questionAccuracy => questionAccuracy.QuestionText)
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