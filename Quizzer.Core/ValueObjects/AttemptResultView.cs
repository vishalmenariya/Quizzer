namespace Quizzer.Core.ValueObjects;

public sealed record AttemptResultView(
    AttemptSummary Summary,
    decimal Percentage,
    TimeSpan TimeTaken,
    bool AreAnswersRevealed,
    DateTime AnswersUnlockAtUtc,
    AttemptReviewDetails? Review);