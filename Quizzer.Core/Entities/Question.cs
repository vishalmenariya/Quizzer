using Quizzer.Core.Exceptions;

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

    private Question(Guid testId, Guid topicId, string questionText, decimal points, bool isAiGenerated)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(questionText);
        EnsureValidPoints(points);

        Id = Guid.NewGuid();
        TestId = testId;
        TopicId = topicId;
        QuestionText = questionText.Trim();
        Points = points;
        IsAiGenerated = isAiGenerated;
    }

    public static Question CreateManual(Guid testId, Guid topicId, string questionText, decimal points)
    {
        return new Question(testId, topicId, questionText, points, isAiGenerated: false);
    }

    public static Question CreateAiGenerated(Guid testId, Guid topicId, string questionText, decimal points)
    {
        return new Question(testId, topicId, questionText, points, isAiGenerated: true);
    }

    public void UpdateDetails(string newText, decimal newPoints, Guid newTopicId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newText);
        EnsureValidPoints(newPoints);

        QuestionText = newText.Trim();
        Points = newPoints;
        TopicId = newTopicId;
    }

    public void AddOption(Option option)
    {
        ArgumentNullException.ThrowIfNull(option);
        _options.Add(option);
    }

    private static void EnsureValidPoints(decimal points)
    {
        if (points <= 0)
            throw new InvalidQuestionException("Question points must be greater than zero.");
    }
}