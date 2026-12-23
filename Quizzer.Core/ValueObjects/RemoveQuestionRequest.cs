namespace Quizzer.Core.ValueObjects;

public sealed record RemoveQuestionRequest
{
    public Guid TestId { get; }
    public Guid QuestionId { get; }
    public Guid ActorId { get; }

    public RemoveQuestionRequest(Guid testId, Guid questionId, Guid actorId)
    {
        if (testId == Guid.Empty)
            throw new ArgumentException("Test ID cannot be empty.", nameof(testId));

        if (questionId == Guid.Empty)
            throw new ArgumentException("Question ID cannot be empty.", nameof(questionId));

        if (actorId == Guid.Empty)
            throw new ArgumentException("Actor ID cannot be empty.", nameof(actorId));

        TestId = testId;
        QuestionId = questionId;
        ActorId = actorId;
    }
}