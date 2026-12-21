using Quizzer.Core.Common;
using Quizzer.Core.Exceptions;

namespace Quizzer.Core.ValueObjects;

public sealed record QuestionDetails
{
    private const int MaxTextLength = 1000;

    public Guid TopicId { get; }
    public string Text { get; }
    public decimal Points { get; }

    public QuestionDetails(Guid topicId, string text, decimal points)
    {
        if (topicId == Guid.Empty)
            throw new ArgumentException("Topic ID cannot be empty.", nameof(topicId));

        EnsureValidPoints(points);

        TopicId = topicId;
        Text = InputValidator.ValidateRequiredText(text, MaxTextLength, nameof(text));
        Points = points;
    }

    private static void EnsureValidPoints(decimal points)
    {
        if (points <= 0)
            throw new InvalidQuestionException("Question points must be greater than zero.");
    }
}