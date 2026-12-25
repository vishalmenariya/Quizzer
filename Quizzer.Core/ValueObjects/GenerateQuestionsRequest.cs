using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;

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

    public void EnsureValid()
    {
        if (TestId == Guid.Empty)
            throw new ArgumentException("Test ID cannot be empty.", nameof(TestId));

        if (TopicId == Guid.Empty)
            throw new ArgumentException("Topic ID cannot be empty.", nameof(TopicId));

        if (!Enum.IsDefined(Difficulty))
            throw new ArgumentOutOfRangeException(nameof(Difficulty), "Invalid difficulty level.");

        if (Count is < 1 or > MaxQuestionCount)
            throw new ArgumentOutOfRangeException(
                nameof(Count),
                $"Question count must be between 1 and {MaxQuestionCount}.");

        if (PointsPerQuestion <= 0m)
            throw new InvalidQuestionException("Points per question must be greater than zero.");

        if (!string.IsNullOrWhiteSpace(FocusArea) && FocusArea.Trim().Length > MaxFocusAreaLength)
            throw new ArgumentException(
                $"Focus area cannot exceed {MaxFocusAreaLength} characters.",
                nameof(FocusArea));
    }
}