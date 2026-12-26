using Quizzer.Core.Exceptions;

namespace Quizzer.Core.Common;

public static class OptionRules
{
    public const int MinCount = 2;
    public const int MaxCount = 6;
    public const int MaxTextLength = 500;

    public static void EnsureValid(
        IReadOnlyList<(string? Text, bool IsCorrect)>? options,
        string errorPrefix = "")
    {
        if (options is null || options.Count < MinCount || options.Count > MaxCount)
            throw new InvalidQuestionException(
                $"{errorPrefix}expected between {MinCount} and {MaxCount} options.");

        var seenTexts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var correctCount = 0;

        foreach (var (text, isCorrect) in options)
        {
            if (string.IsNullOrWhiteSpace(text))
                throw new InvalidQuestionException($"{errorPrefix}contains an empty or null option.");

            var trimmed = text.Trim();
            if (trimmed.Length > MaxTextLength)
                throw new InvalidQuestionException(
                    $"{errorPrefix}an option exceeds {MaxTextLength} characters.");

            if (!seenTexts.Add(trimmed))
                throw new InvalidQuestionException($"{errorPrefix}options must be unique.");

            if (isCorrect)
                correctCount++;
        }

        if (correctCount != 1)
            throw new InvalidQuestionException(
                $"{errorPrefix}must have exactly one correct option (found {correctCount}).");
    }
}