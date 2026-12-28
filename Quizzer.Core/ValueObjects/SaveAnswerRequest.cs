using Quizzer.Core.Common;

namespace Quizzer.Core.ValueObjects;

public sealed record SaveAnswerRequest
{
    public Guid AttemptId { get; }
    public Guid QuestionId { get; }
    public Guid? SelectedOptionId { get; }

    public SaveAnswerRequest(
        Guid attemptId,
        Guid questionId,
        Guid? selectedOptionId)
    {
        Guard.AgainstEmpty(attemptId, "Attempt ID", nameof(attemptId));
        Guard.AgainstEmpty(questionId, "Question ID", nameof(questionId));

        if (selectedOptionId.HasValue)
            Guard.AgainstEmpty(selectedOptionId.Value, "Selected option ID", nameof(selectedOptionId));

        AttemptId = attemptId;
        QuestionId = questionId;
        SelectedOptionId = selectedOptionId;
    }
}