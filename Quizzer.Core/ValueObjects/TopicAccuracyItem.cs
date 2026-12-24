namespace Quizzer.Core.ValueObjects;

public sealed record TopicAccuracyItem(
    Guid TopicId,
    string TopicName,
    int QuestionCount,
    int TotalResponses,
    int CorrectCount,
    int SkippedCount,
    decimal AccuracyPercentage);