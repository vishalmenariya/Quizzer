using Quizzer.Core.Enums;

namespace Quizzer.Core.ValueObjects;

public sealed record StudentTestListingItem(
    Guid TestId,
    string Title,
    string Description,
    TestStatus Status,
    DateTime StartTimeUtc,
    DateTime EndTimeUtc,
    int DurationMinutes,
    int QuestionCount,
    decimal TotalPoints,
    AttemptStatus? AttemptStatus,
    decimal? AttemptScore,
    Guid? AttemptId);