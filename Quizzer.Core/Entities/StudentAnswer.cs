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

    private StudentAnswer(Guid attemptId, Guid questionId, Guid? selectedOptionId, DateTime answeredAtUtc)
    {
        Id = Guid.NewGuid();
        AttemptId = attemptId;
        QuestionId = questionId;
        SelectedOptionId = selectedOptionId;
        AnsweredAtUtc = answeredAtUtc;
    }

    public static StudentAnswer RecordSelection(
        Guid attemptId,
        Guid questionId,
        Guid selectedOptionId,
        DateTime answeredAtUtc)
    {
        return new StudentAnswer(attemptId, questionId, selectedOptionId, answeredAtUtc);
    }

    public static StudentAnswer RecordSkipped(Guid attemptId, Guid questionId, DateTime answeredAtUtc)
    {
        return new StudentAnswer(attemptId, questionId, selectedOptionId: null, answeredAtUtc);
    }

    public void ChangeSelection(Guid newOptionId, DateTime answeredAtUtc)
    {
        SelectedOptionId = newOptionId;
        AnsweredAtUtc = answeredAtUtc;
    }

    public void ClearSelection(DateTime answeredAtUtc)
    {
        SelectedOptionId = null;
        AnsweredAtUtc = answeredAtUtc;
    }
}