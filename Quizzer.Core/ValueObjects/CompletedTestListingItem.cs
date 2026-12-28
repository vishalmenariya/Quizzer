using Quizzer.Core.Enums;

namespace Quizzer.Core.ValueObjects;

public sealed record CompletedTestListingItem(
    Guid TestId,
    string Title,
    DateTime EndTimeUtc,
    int QuestionCount,
    decimal TotalPoints,
    AttemptStatus? StudentAttemptStatus,
    decimal? StudentScore);