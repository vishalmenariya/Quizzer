using Quizzer.Core.Enums;

namespace Quizzer.Core.ValueObjects;

public sealed record AttemptSummary(
    Guid AttemptId,
    Guid TestId,
    string TestTitle,
    AttemptStatus Status,
    decimal Score,
    decimal TotalPoints,
    DateTime StartedAtUtc,
    DateTime? SubmittedAtUtc,
    int AnsweredCount,
    int TotalQuestions);