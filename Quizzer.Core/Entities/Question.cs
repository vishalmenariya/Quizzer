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
        _options.Add(option);
    }
}