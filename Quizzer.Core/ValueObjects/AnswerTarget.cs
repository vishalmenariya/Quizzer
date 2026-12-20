namespace Quizzer.Core.ValueObjects;

public sealed record AnswerTarget
{
    public Guid AttemptId { get; }
    public Guid QuestionId { get; }

    public AnswerTarget(Guid attemptId, Guid questionId)
    {
        if (attemptId == Guid.Empty)
            throw new ArgumentException("Attempt ID cannot be empty.", nameof(attemptId));

        if (questionId == Guid.Empty)
            throw new ArgumentException("Question ID cannot be empty.", nameof(questionId));

        AttemptId = attemptId;
        QuestionId = questionId;
    }
}