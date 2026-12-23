using Quizzer.Core.Exceptions;

namespace Quizzer.Core.ValueObjects;

public sealed record AddManualQuestionRequest
{
    private const int MinOptionCount = 2;

    public Guid TestId { get; }
    public Guid ActorId { get; }
    public QuestionDetails Details { get; }
    public IReadOnlyList<OptionInput> Options { get; }

    public AddManualQuestionRequest(
        Guid testId,
        Guid actorId,
        QuestionDetails details,
        IReadOnlyList<OptionInput> options)
    {
        if (testId == Guid.Empty)
            throw new ArgumentException("Test ID cannot be empty.", nameof(testId));

        if (actorId == Guid.Empty)
            throw new ArgumentException("Actor ID cannot be empty.", nameof(actorId));

        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(options);

        var copy = options.ToList();
        EnsureValidOptions(copy);

        TestId = testId;
        ActorId = actorId;
        Details = details;
        Options = copy.AsReadOnly();
    }

    private static void EnsureValidOptions(IReadOnlyCollection<OptionInput> options)
    {
        if (options.Any(o => o is null))
            throw new InvalidQuestionException("Options cannot contain null entries.");

        if (options.Count < MinOptionCount)
            throw new InvalidQuestionException($"A question must have at least {MinOptionCount} options.");

        var distinctCount = options
            .Select(o => o.Text)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();

        if (distinctCount != options.Count)
            throw new InvalidQuestionException("Question options must be unique.");

        var correctCount = options.Count(o => o.IsCorrect);
        if (correctCount != 1)
            throw new InvalidQuestionException("A question must have exactly one correct option.");
    }
}