namespace Quizzer.Core.ValueObjects;

public sealed record RemoveQuestionRequest
{
    public Guid TestId { get; }
    public Guid QuestionId { get; }

    public RemoveQuestionRequest(Guid testId, Guid questionId)
    {
        if (testId == Guid.Empty)
            throw new ArgumentException("Test ID cannot be empty.", nameof(testId));

        if (questionId == Guid.Empty)
            throw new ArgumentException("Question ID cannot be empty.", nameof(questionId));

        TestId = testId;
        QuestionId = questionId;
    }
}