using Quizzer.Core.Enums;

namespace Quizzer.Core.ValueObjects;

public sealed record AdminTestListingItem(
    Guid TestId,
    string Title,
    string TeacherName,
    TestStatus Status,
    bool IsArchived,
    DateTime StartTimeUtc,
    DateTime EndTimeUtc,
    int QuestionCount);