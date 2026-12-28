using Quizzer.Core.Enums;

namespace Quizzer.Core.ValueObjects;

public sealed record LeaderboardView(
    Guid TestId,
    string TestTitle,
    TestStatus Status,
    decimal TotalPoints,
    IReadOnlyList<LeaderboardEntry> Entries);