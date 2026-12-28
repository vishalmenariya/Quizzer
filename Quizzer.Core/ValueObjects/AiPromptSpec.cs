using Quizzer.Core.Common;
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
        Guard.AgainstInvalidEnum(difficulty, "Invalid difficulty level.", nameof(difficulty));
        Guard.AgainstOutOfRange(count, 1, GenerateQuestionsRequest.MaxQuestionCount, "Question count", nameof(count));

        TopicName = topicName.Trim();
        Difficulty = difficulty;
        Count = count;
        FocusArea = GenerateQuestionsRequest.NormalizeFocusArea(focusArea, nameof(focusArea));
    }
}