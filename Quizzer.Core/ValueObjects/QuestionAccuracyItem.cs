namespace Quizzer.Core.ValueObjects;

public sealed record QuestionAccuracyItem(
    Guid QuestionId,
    string TopicName,
    string QuestionText,
    decimal Points,
    int TotalResponses,
    int CorrectCount,
    int SkippedCount,
    decimal AccuracyPercentage);