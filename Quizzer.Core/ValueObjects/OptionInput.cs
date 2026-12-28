using Quizzer.Core.Common;

namespace Quizzer.Core.ValueObjects;

public sealed record OptionInput
{
    public string Text { get; }
    public bool IsCorrect { get; }

    public OptionInput(string text, bool isCorrect)
    {
        Text = InputValidator.ValidateRequiredText(text, OptionRules.MaxTextLength, nameof(text));
        IsCorrect = isCorrect;
    }
}