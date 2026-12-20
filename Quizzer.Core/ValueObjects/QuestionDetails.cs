using Quizzer.Core.Exceptions;

namespace Quizzer.Core.ValueObjects;

public sealed record QuestionDetails
{
    public Guid TopicId { get; }
    public string Text { get; }
    public decimal Points { get; }

    public QuestionDetails(Guid topicId, string text, decimal points)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        EnsureValidPoints(points);

        TopicId = topicId;
        Text = text.Trim();
        Points = points;
    }

    private static void EnsureValidPoints(decimal points)
    {
        if (points <= 0)
            throw new InvalidQuestionException("Question points must be greater than zero.");
    }
}