using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Entities;

public sealed class StudentAnswer
{
    public Guid Id { get; private set; }
    public Guid AttemptId { get; private set; }
    public Guid QuestionId { get; private set; }
    public Guid? SelectedOptionId { get; private set; }
    public DateTime AnsweredAtUtc { get; private set; }

    public TestAttempt Attempt { get; private set; } = null!;
    public Question Question { get; private set; } = null!;
    public Option? SelectedOption { get; private set; }

    private StudentAnswer()
    {
    }

    private StudentAnswer(AnswerTarget target, Guid? selectedOptionId, DateTime answeredAtUtc)
    {
        ArgumentNullException.ThrowIfNull(target);

        Id = Guid.NewGuid();
        AttemptId = target.AttemptId;
        QuestionId = target.QuestionId;
        SelectedOptionId = selectedOptionId;
        AnsweredAtUtc = answeredAtUtc;
    }

    public static StudentAnswer RecordSelection(
        AnswerTarget target,
        Guid selectedOptionId,
        DateTime answeredAtUtc)
    {
        if (selectedOptionId == Guid.Empty)
            throw new ArgumentException("Selected option ID cannot be empty.", nameof(selectedOptionId));

        return new StudentAnswer(target, selectedOptionId, answeredAtUtc);
    }

    public static StudentAnswer RecordSkipped(AnswerTarget target, DateTime answeredAtUtc)
    {
        return new StudentAnswer(target, selectedOptionId: null, answeredAtUtc);
    }

    public void ChangeSelection(Guid newOptionId, DateTime answeredAtUtc)
    {
        if (newOptionId == Guid.Empty)
            throw new ArgumentException("Selected option ID cannot be empty.", nameof(newOptionId));

        SelectedOptionId = newOptionId;
        AnsweredAtUtc = answeredAtUtc;
    }

    public void ClearSelection(DateTime answeredAtUtc)
    {
        SelectedOptionId = null;
        AnsweredAtUtc = answeredAtUtc;
    }
}