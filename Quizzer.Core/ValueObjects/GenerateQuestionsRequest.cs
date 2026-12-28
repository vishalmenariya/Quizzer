using Quizzer.Core.Common;
using Quizzer.Core.Enums;

namespace Quizzer.Core.ValueObjects;

public sealed record GenerateQuestionsRequest
{
    public const int MaxQuestionCount = 10;
    public const int MaxFocusAreaLength = 300;

    public required Guid TestId { get; init; }
    public required Guid TopicId { get; init; }
    public QuestionDifficulty Difficulty { get; init; } = QuestionDifficulty.Medium;
    public int Count { get; init; } = 3;
    public decimal PointsPerQuestion { get; init; } = 1m;
    public string? FocusArea { get; init; }

    public static string? NormalizeFocusArea(string? focusArea, string paramName = nameof(FocusArea))
    {
        var trimmed = InputValidator.ValidateOptionalText(focusArea, MaxFocusAreaLength, "Focus area", paramName);
        return trimmed.Length == 0 ? null : trimmed;
    }

    public void EnsureValid()
    {
        Guard.AgainstEmpty(TestId, "Test ID", nameof(TestId));
        Guard.AgainstEmpty(TopicId, "Topic ID", nameof(TopicId));
        Guard.AgainstInvalidEnum(Difficulty, "Invalid difficulty level.", nameof(Difficulty));
        Guard.AgainstOutOfRange(Count, 1, MaxQuestionCount, "Question count", nameof(Count));
        QuestionDetails.EnsureValidPoints(PointsPerQuestion, "Points per question must be greater than zero.");
        NormalizeFocusArea(FocusArea);
    }
}