using Quizzer.Core.Common;
using Quizzer.Core.Exceptions;

namespace Quizzer.Core.ValueObjects;

public sealed record QuestionDetails
{
    public const int MaxTextLength = 1000;

    public Guid TopicId { get; }
    public string Text { get; }
    public decimal Points { get; }

    public QuestionDetails(Guid topicId, string text, decimal points)
    {
        Guard.AgainstEmpty(topicId, "Topic ID", nameof(topicId));
        EnsureValidPoints(points);

        TopicId = topicId;
        Text = InputValidator.ValidateRequiredText(text, MaxTextLength, nameof(text));
        Points = points;
    }

    public static void EnsureValidPoints(
        decimal points,
        string message = "Question points must be greater than zero.")
    {
        if (points <= 0m)
            throw new InvalidQuestionException(message);
    }
}