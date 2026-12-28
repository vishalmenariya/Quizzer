using Quizzer.Core.Common;

namespace Quizzer.Core.ValueObjects;

public sealed record AnswerTarget
{
    public Guid AttemptId { get; }
    public Guid QuestionId { get; }

    public AnswerTarget(Guid attemptId, Guid questionId)
    {
        Guard.AgainstEmpty(attemptId, "Attempt ID", nameof(attemptId));
        Guard.AgainstEmpty(questionId, "Question ID", nameof(questionId));

        AttemptId = attemptId;
        QuestionId = questionId;
    }
}