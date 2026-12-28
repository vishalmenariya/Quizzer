using Quizzer.Core.Common;
using Quizzer.Core.Exceptions;

namespace Quizzer.Core.ValueObjects;

public sealed record AddManualQuestionRequest
{
    public Guid TestId { get; }
    public QuestionDetails Details { get; }
    public IReadOnlyList<OptionInput> Options { get; }

    public AddManualQuestionRequest(
        Guid testId,
        QuestionDetails details,
        IReadOnlyList<OptionInput> options)
    {
        Guard.AgainstEmpty(testId, "Test ID", nameof(testId));

        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(options);

        var copiedOptions = options.ToList();
        if (copiedOptions.Any(option => option is null))
            throw new InvalidQuestionException("Options cannot contain null entries.");

        OptionRules.EnsureValid(
            copiedOptions.Select(option => ((string?)option.Text, option.IsCorrect)).ToList());

        TestId = testId;
        Details = details;
        Options = copiedOptions.AsReadOnly();
    }
}