using Quizzer.Core.Entities;

namespace Quizzer.Core.ValueObjects;

public sealed record StudentAttemptSession(
    TestAttempt Attempt,
    string TestTitle,
    DateTime EffectiveDeadlineUtc,
    decimal TotalPoints,
    IReadOnlyList<StudentQuestionView> Questions);