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
        if (testId == Guid.Empty)
            throw new ArgumentException("Test ID cannot be empty.", nameof(testId));

        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(options);

        var copy = options.ToList();
        if (copy.Any(o => o is null))
            throw new InvalidQuestionException("Options cannot contain null entries.");

        OptionRules.EnsureValid(copy.Select(o => ((string?)o.Text, o.IsCorrect)).ToList());

        TestId = testId;
        Details = details;
        Options = copy.AsReadOnly();
    }
}