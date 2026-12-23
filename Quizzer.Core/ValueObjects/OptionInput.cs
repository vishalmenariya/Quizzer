using Quizzer.Core.Common;

namespace Quizzer.Core.ValueObjects;

public sealed record OptionInput
{
    private const int MaxTextLength = 500;

    public string Text { get; }
    public bool IsCorrect { get; }

    public OptionInput(string text, bool isCorrect)
    {
        Text = InputValidator.ValidateRequiredText(text, MaxTextLength, nameof(text));
        IsCorrect = isCorrect;
    }
}