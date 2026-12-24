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
        if (testId == Guid.Empty)
            throw new ArgumentException("Test ID cannot be empty.", nameof(testId));

        if (questionId == Guid.Empty)
            throw new ArgumentException("Question ID cannot be empty.", nameof(questionId));

        ArgumentNullException.ThrowIfNull(details);

        TestId = testId;
        QuestionId = questionId;
        Details = details;
    }
}