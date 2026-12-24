using Quizzer.Core.Enums;

namespace Quizzer.Core.ValueObjects;

public sealed record TeacherTestReport(
    Guid TestId,
    string TestTitle,
    TestStatus Status,
    int QuestionCount,
    decimal TotalPoints,
    TestAttemptCounts Counts,
    TestScoreStats? ScoreStats,
    IReadOnlyList<TopicAccuracyItem> TopicAccuracies,
    IReadOnlyList<QuestionAccuracyItem> QuestionAccuracies);