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
        if (attemptId == Guid.Empty)
            throw new ArgumentException("Attempt ID cannot be empty.", nameof(attemptId));

        if (questionId == Guid.Empty)
            throw new ArgumentException("Question ID cannot be empty.", nameof(questionId));

        if (selectedOptionId.HasValue && selectedOptionId.Value == Guid.Empty)
            throw new ArgumentException("Selected option ID cannot be empty.", nameof(selectedOptionId));

        AttemptId = attemptId;
        QuestionId = questionId;
        SelectedOptionId = selectedOptionId;
    }
}