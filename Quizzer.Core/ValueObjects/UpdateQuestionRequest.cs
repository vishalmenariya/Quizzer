using Quizzer.Core.Common;

namespace Quizzer.Core.ValueObjects;

public sealed record UpdateQuestionRequest
{
    public Guid TestId { get; }
    public Guid QuestionId { get; }
    public QuestionDetails Details { get; }

    public UpdateQuestionRequest(
        Guid testId,
        Guid questionId,
        QuestionDetails details)
    {
        Guard.AgainstEmpty(testId, "Test ID", nameof(testId));

        Guard.AgainstEmpty(questionId, "Question ID", nameof(questionId));

        ArgumentNullException.ThrowIfNull(details);

        TestId = testId;
        QuestionId = questionId;
        Details = details;
    }
}