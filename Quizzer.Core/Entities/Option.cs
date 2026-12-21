using Quizzer.Core.Common;

namespace Quizzer.Core.Entities;

public sealed class Option
{
    public Guid Id { get; private set; }
    public Guid QuestionId { get; private set; }
    public string OptionText { get; private set; } = string.Empty;
    public bool IsCorrect { get; private set; }

    public Question Question { get; private set; } = null!;

    private Option()
    {
    }

    private Option(Guid questionId, string optionText, bool isCorrect)
    {
        if (questionId == Guid.Empty)
            throw new ArgumentException("Question ID cannot be empty.", nameof(questionId));

        Id = Guid.NewGuid();
        QuestionId = questionId;
        OptionText = InputValidator.ValidateRequiredText(optionText, maxLength: 500, nameof(optionText));
        IsCorrect = isCorrect;
    }

    public static Option CreateCorrect(Guid questionId, string optionText)
    {
        return new Option(questionId, optionText, isCorrect: true);
    }

    public static Option CreateIncorrect(Guid questionId, string optionText)
    {
        return new Option(questionId, optionText, isCorrect: false);
    }

    public void UpdateText(string newText)
    {
        OptionText = InputValidator.ValidateRequiredText(newText, maxLength: 500, nameof(newText));
    }

    public void MarkAsCorrect()
    {
        IsCorrect = true;
    }

    public void MarkAsIncorrect()
    {
        IsCorrect = false;
    }
}