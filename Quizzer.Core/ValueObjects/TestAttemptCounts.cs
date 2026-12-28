namespace Quizzer.Core.ValueObjects;

public sealed record TestAttemptCounts(
    int TotalAttempts,
    int SubmittedCount,
    int AutoSubmittedCount,
    int InProgressCount);