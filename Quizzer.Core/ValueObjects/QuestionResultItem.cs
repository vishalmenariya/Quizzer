using Quizzer.Core.Enums;

namespace Quizzer.Core.ValueObjects;

public sealed record QuestionResultItem(
    Guid QuestionId,
    string TopicName,
    string QuestionText,
    decimal Points,
    decimal PointsEarned,
    string? SelectedOptionText,
    string CorrectOptionText,
    AnswerOutcome Outcome);