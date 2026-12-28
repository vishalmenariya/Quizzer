using Quizzer.Core.Common;
using Quizzer.Core.Exceptions;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Entities;

public sealed class Question
{
    private readonly List<Option> _options = new();

    public Guid Id { get; private set; }
    public Guid TestId { get; private set; }
    public Guid TopicId { get; private set; }
    public string QuestionText { get; private set; } = string.Empty;
    public decimal Points { get; private set; }
    public bool IsAiGenerated { get; private set; }

    public Test Test { get; private set; } = null!;
    public Topic Topic { get; private set; } = null!;
    public IReadOnlyCollection<Option> Options => _options.AsReadOnly();

    private Question()
    {
    }

    private Question(Guid testId, QuestionDetails details, bool isAiGenerated)
    {
        Guard.AgainstEmpty(testId, "Test ID", nameof(testId));

        ArgumentNullException.ThrowIfNull(details);

        Id = Guid.NewGuid();
        TestId = testId;
        TopicId = details.TopicId;
        QuestionText = details.Text;
        Points = details.Points;
        IsAiGenerated = isAiGenerated;
    }

    public static Question CreateManual(Guid testId, QuestionDetails details)
    {
        return new Question(testId, details, isAiGenerated: false);
    }

    public static Question CreateAiGenerated(Guid testId, QuestionDetails details)
    {
        return new Question(testId, details, isAiGenerated: true);
    }

    public void UpdateDetails(QuestionDetails newDetails)
    {
        ArgumentNullException.ThrowIfNull(newDetails);

        TopicId = newDetails.TopicId;
        QuestionText = newDetails.Text;
        Points = newDetails.Points;
    }

    public void AddOption(Option option)
    {
        ArgumentNullException.ThrowIfNull(option);

        if (option.QuestionId != Id)
            throw new ArgumentException("Option does not belong to this question.", nameof(option));

        if (_options.Count >= OptionRules.MaxCount)
            throw new InvalidQuestionException($"A question cannot have more than {OptionRules.MaxCount} options.");

        if (_options.Any(existingOption =>
                string.Equals(existingOption.OptionText, option.OptionText, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidQuestionException("Question options must be unique.");

        if (option.IsCorrect && _options.Any(existingOption => existingOption.IsCorrect))
            throw new InvalidQuestionException("A question can have only one correct option.");

        _options.Add(option);
    }
}