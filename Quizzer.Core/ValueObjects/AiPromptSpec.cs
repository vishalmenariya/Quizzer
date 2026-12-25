using Quizzer.Core.Enums;

namespace Quizzer.Core.ValueObjects;

public sealed record AiPromptSpec
{
    public string TopicName { get; }
    public QuestionDifficulty Difficulty { get; }
    public int Count { get; }
    public string? FocusArea { get; }

    public AiPromptSpec(
        string topicName,
        QuestionDifficulty difficulty,
        int count,
        string? focusArea = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(topicName);

        if (!Enum.IsDefined(difficulty))
            throw new ArgumentOutOfRangeException(nameof(difficulty), "Invalid difficulty level.");

        if (count is < 1 or > GenerateQuestionsRequest.MaxQuestionCount)
            throw new ArgumentOutOfRangeException(
                nameof(count),
                $"Question count must be between 1 and {GenerateQuestionsRequest.MaxQuestionCount}.");

        var trimmedFocus = string.IsNullOrWhiteSpace(focusArea) ? null : focusArea.Trim();
        if (trimmedFocus is not null && trimmedFocus.Length > GenerateQuestionsRequest.MaxFocusAreaLength)
            throw new ArgumentException(
                $"Focus area cannot exceed {GenerateQuestionsRequest.MaxFocusAreaLength} characters.",
                nameof(focusArea));

        TopicName = topicName.Trim();
        Difficulty = difficulty;
        Count = count;
        FocusArea = trimmedFocus;
    }
}