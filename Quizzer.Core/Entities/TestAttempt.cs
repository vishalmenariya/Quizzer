using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;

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
        Id = Guid.NewGuid();
        TestId = testId;
        StudentId = studentId;
        StartedAtUtc = startedAtUtc;
        Status = AttemptStatus.InProgress;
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
        if (Status != AttemptStatus.InProgress)
            throw new AttemptAlreadyFinalizedException(Id);

        Score = finalScore;
        SubmittedAtUtc = submittedAtUtc;
        Status = finalStatus;
    }
}