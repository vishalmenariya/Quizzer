using Quizzer.Core.Common;
using Quizzer.Core.Exceptions;

namespace Quizzer.Core.ValueObjects;

public sealed record GeneratedQuestionDraft(
    string QuestionText,
    IReadOnlyList<GeneratedOptionDraft> Options)
{
    private const int MaxQuestionLength = 1000;

    public void EnsureValid(int draftNumber)
    {
        if (string.IsNullOrWhiteSpace(QuestionText))
            throw new InvalidQuestionException($"Draft {draftNumber}: question text is empty.");

        if (QuestionText.Trim().Length > MaxQuestionLength)
            throw new InvalidQuestionException(
                $"Draft {draftNumber}: question text exceeds {MaxQuestionLength} characters.");

        var optionTuples = Options?
            .Select(o => o is null ? ((string?)null, false) : (o.Text, o.IsCorrect))
            .ToList();

        OptionRules.EnsureValid(optionTuples, $"Draft {draftNumber}: ");
    }
}