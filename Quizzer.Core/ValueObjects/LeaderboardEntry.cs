using Quizzer.Core.Enums;

namespace Quizzer.Core.ValueObjects;

public sealed record LeaderboardEntry(
    int Rank,
    Guid StudentId,
    string StudentName,
    decimal Score,
    decimal TotalPoints,
    decimal Percentage,
    AttemptStatus Status,
    TimeSpan TimeTaken,
    DateTime SubmittedAtUtc);