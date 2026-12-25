using Quizzer.Core.Exceptions;

namespace Quizzer.Core.ValueObjects;

public sealed record GeneratedQuestionDraft(
    string QuestionText,
    IReadOnlyList<GeneratedOptionDraft> Options)
{
    private const int MaxQuestionLength = 1000;
    private const int MaxOptionLength = 500;
    private const int MinOptionCount = 2;
    private const int MaxOptionCount = 6;

    public void EnsureValid(int draftNumber)
    {
        if (string.IsNullOrWhiteSpace(QuestionText))
            throw new InvalidQuestionException($"Draft {draftNumber}: question text is empty.");

        if (QuestionText.Trim().Length > MaxQuestionLength)
            throw new InvalidQuestionException(
                $"Draft {draftNumber}: question text exceeds {MaxQuestionLength} characters.");

        if (Options is null || Options.Count < MinOptionCount || Options.Count > MaxOptionCount)
            throw new InvalidQuestionException(
                $"Draft {draftNumber}: expected between {MinOptionCount} and {MaxOptionCount} options.");

        var seenTexts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var correctCount = 0;

        foreach (var option in Options)
        {
            if (option is null || string.IsNullOrWhiteSpace(option.Text))
                throw new InvalidQuestionException($"Draft {draftNumber}: contains an empty option.");

            var trimmed = option.Text.Trim();
            if (trimmed.Length > MaxOptionLength)
                throw new InvalidQuestionException(
                    $"Draft {draftNumber}: an option exceeds {MaxOptionLength} characters.");

            if (!seenTexts.Add(trimmed))
                throw new InvalidQuestionException($"Draft {draftNumber}: options must be unique.");

            if (option.IsCorrect)
                correctCount++;
        }

        if (correctCount != 1)
            throw new InvalidQuestionException(
                $"Draft {draftNumber}: must have exactly one correct option (found {correctCount}).");
    }
}