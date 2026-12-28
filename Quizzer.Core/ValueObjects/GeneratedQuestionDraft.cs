using Quizzer.Core.Common;
using Quizzer.Core.Exceptions;

namespace Quizzer.Core.ValueObjects;

public sealed record GeneratedQuestionDraft(
    string QuestionText,
    IReadOnlyList<GeneratedOptionDraft> Options)
{
    public void EnsureValid(int draftNumber)
    {
        if (string.IsNullOrWhiteSpace(QuestionText))
            throw new InvalidQuestionException($"Draft {draftNumber}: question text is empty.");

        if (QuestionText.Trim().Length > QuestionDetails.MaxTextLength)
            throw new InvalidQuestionException(
                $"Draft {draftNumber}: question text exceeds {QuestionDetails.MaxTextLength} characters.");

        var optionEntries = Options?
            .Select(option => option is null ? ((string?)null, false) : (option.Text, option.IsCorrect))
            .ToList();

        OptionRules.EnsureValid(optionEntries, $"Draft {draftNumber}: ");
    }
}