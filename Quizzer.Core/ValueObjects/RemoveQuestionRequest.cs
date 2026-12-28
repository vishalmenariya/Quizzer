using Quizzer.Core.Common;

namespace Quizzer.Core.ValueObjects;

public sealed record RemoveQuestionRequest
{
    public Guid TestId { get; }
    public Guid QuestionId { get; }

    public RemoveQuestionRequest(Guid testId, Guid questionId)
    {
        Guard.AgainstEmpty(testId, "Test ID", nameof(testId));

        Guard.AgainstEmpty(questionId, "Question ID", nameof(questionId));

        TestId = testId;
        QuestionId = questionId;
    }
}