namespace Quizzer.Core.ValueObjects;

public sealed record AttemptReviewDetails(
    int CorrectCount,
    int IncorrectCount,
    int SkippedCount,
    IReadOnlyList<TopicAccuracyItem> TopicBreakdown,
    IReadOnlyList<QuestionResultItem> Questions);