using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Entities;

public sealed class TestAttempt
{
    private readonly List<StudentAnswer> _answers = new();

    public Guid Id { get; private set; }
    public Guid TestId { get; private set; }
    public Guid StudentId { get; private set; }
    public DateTime StartedAtUtc { get; private set; }
    public DateTime? SubmittedAtUtc { get; private set; }
    public decimal Score { get; private set; }
    public AttemptStatus Status { get; private set; }

    public Test Test { get; private set; } = null!;
    public User Student { get; private set; } = null!;
    public IReadOnlyCollection<StudentAnswer> Answers => _answers.AsReadOnly();

    private TestAttempt()
    {
    }

    public TestAttempt(Guid testId, Guid studentId, DateTime startedAtUtc)
    {
        if (testId == Guid.Empty)
            throw new ArgumentException("Test ID cannot be empty.", nameof(testId));

        if (studentId == Guid.Empty)
            throw new ArgumentException("Student ID cannot be empty.", nameof(studentId));

        Id = Guid.NewGuid();
        TestId = testId;
        StudentId = studentId;
        StartedAtUtc = startedAtUtc;
        Status = AttemptStatus.InProgress;
    }

    public void EnsureOwnedBy(Guid studentId)
    {
        if (StudentId != studentId)
            throw new UnauthorizedAttemptAccessException(studentId, Id);
    }

    public void EnsureInProgress()
    {
        if (Status != AttemptStatus.InProgress)
            throw new AttemptAlreadyFinalizedException(Id);
    }

    public StudentAnswer SaveOrUpdateAnswer(
        Guid questionId,
        Guid? selectedOptionId,
        DateTime answeredAtUtc)
    {
        EnsureInProgress();

        if (questionId == Guid.Empty)
            throw new ArgumentException("Question ID cannot be empty.", nameof(questionId));

        var existing = _answers.FirstOrDefault(a => a.QuestionId == questionId);
        if (existing is null)
        {
            var target = new AnswerTarget(Id, questionId);
            var created = selectedOptionId.HasValue
                ? StudentAnswer.RecordSelection(target, selectedOptionId.Value, answeredAtUtc)
                : StudentAnswer.RecordSkipped(target, answeredAtUtc);

            _answers.Add(created);
            return created;
        }

        if (selectedOptionId.HasValue)
            existing.ChangeSelection(selectedOptionId.Value, answeredAtUtc);
        else
            existing.ClearSelection(answeredAtUtc);

        return existing;
    }

    public void SubmitManually(decimal finalScore, DateTime submittedAtUtc)
    {
        FinalizeAttempt(finalScore, submittedAtUtc, AttemptStatus.Submitted);
    }

    public void AutoSubmit(decimal finalScore, DateTime submittedAtUtc)
    {
        FinalizeAttempt(finalScore, submittedAtUtc, AttemptStatus.AutoSubmitted);
    }

    private void FinalizeAttempt(decimal finalScore, DateTime submittedAtUtc, AttemptStatus finalStatus)
    {
        EnsureInProgress();

        if (finalScore < 0m)
            throw new ArgumentOutOfRangeException(nameof(finalScore), "Final score cannot be negative.");

        if (submittedAtUtc < StartedAtUtc)
            throw new ArgumentException("Submission time cannot be earlier than start time.", nameof(submittedAtUtc));

        Score = finalScore;
        SubmittedAtUtc = submittedAtUtc;
        Status = finalStatus;
    }
}