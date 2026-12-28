using Quizzer.Core.Common;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Entities;

public sealed class Test
{
    private readonly List<Question> _questions = new();

    public Guid Id { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public Guid CreatedByTeacherId { get; private set; }
    public TestSchedule Schedule { get; private set; } = null!;
    public bool IsArchived { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public User CreatedByTeacher { get; private set; } = null!;
    public IReadOnlyCollection<Question> Questions => _questions.AsReadOnly();

    private Test()
    {
    }

    public Test(TestMetadata metadata, Guid teacherId, TestSchedule schedule, DateTime createdAtUtc)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(schedule);
        Guard.AgainstEmpty(teacherId, "Teacher ID", nameof(teacherId));

        Id = Guid.NewGuid();
        Title = metadata.Title;
        Description = metadata.Description;
        CreatedByTeacherId = teacherId;
        Schedule = schedule;
        CreatedAtUtc = createdAtUtc;
    }

    // Queries
    public TestStatus GetStatus(DateTime currentUtc) => Schedule.DetermineStatusAt(currentUtc);

    public decimal GetTotalPoints() => _questions.Sum(question => question.Points);

    public decimal CalculateScore(TestAttempt attempt)
    {
        ArgumentNullException.ThrowIfNull(attempt);

        if (attempt.TestId != Id)
            throw new ArgumentException("Attempt does not belong to this test.", nameof(attempt));

        var selectedOptionByQuestionId = attempt.Answers
            .Where(answer => answer.SelectedOptionId.HasValue)
            .ToDictionary(answer => answer.QuestionId, answer => answer.SelectedOptionId!.Value);

        decimal totalScore = 0m;
        foreach (var question in _questions)
        {
            if (!selectedOptionByQuestionId.TryGetValue(question.Id, out var selectedOptionId))
                continue;

            if (question.Options.Any(option => option.Id == selectedOptionId && option.IsCorrect))
                totalScore += question.Points;
        }

        return totalScore;
    }

    // Preconditions
    public void EnsureCanViewDetails(User actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        EnsureOwnerOrAdmin(actor);
    }

    public void EnsureCanBeStarted(DateTime currentUtc)
    {
        if (IsArchived)
            throw new TestNotAvailableException(Id, "This test is archived.");

        if (_questions.Count == 0)
            throw new TestNotAvailableException(Id, "This test has no questions yet.");

        var status = GetStatus(currentUtc);
        if (status == TestStatus.Scheduled)
            throw new TestNotLiveException(Id, "This test has not started yet.");

        if (status == TestStatus.Completed)
            throw new TestNotLiveException(Id, "This test has already ended.");
    }

    public void EnsureCanViewLeaderboard(User actor, DateTime currentUtc)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (actor.Role == UserRole.Admin || actor.Id == CreatedByTeacherId)
            return;

        if (actor.Role != UserRole.Student)
            throw new UnauthorizedTestAccessException(actor.Id, Id);

        if (!Schedule.HasEnded(currentUtc))
            throw new LeaderboardLockedException(Schedule.EndTimeUtc);
    }

    public void EnsureCanModify(User actor, DateTime currentUtc)
    {
        ArgumentNullException.ThrowIfNull(actor);
        EnsureOwnerOrAdmin(actor);

        if (IsArchived)
            throw new TestNotAvailableException(Id, "Archived tests can no longer be modified.");

        EnsureNotStarted(currentUtc);
    }

    private void EnsureOwnerOrAdmin(User actor)
    {
        var isCreator = actor.Id == CreatedByTeacherId;
        var isAdmin = actor.Role == UserRole.Admin;

        if (!isCreator && !isAdmin)
            throw new UnauthorizedTestAccessException(actor.Id, Id);
    }

    private void EnsureNotStarted(DateTime currentUtc)
    {
        if (Schedule.HasStarted(currentUtc))
            throw new TestAlreadyStartedException(Id);
    }

    // Mutations
    public void UpdateMetadata(TestMetadata newMetadata, User actor, DateTime currentUtc)
    {
        ArgumentNullException.ThrowIfNull(newMetadata);
        EnsureCanModify(actor, currentUtc);

        Title = newMetadata.Title;
        Description = newMetadata.Description;
    }

    public void Reschedule(TestSchedule newSchedule, User actor, DateTime currentUtc)
    {
        ArgumentNullException.ThrowIfNull(newSchedule);
        EnsureCanModify(actor, currentUtc);

        Schedule = newSchedule;
    }

    public void AddQuestion(Question question, User actor, DateTime currentUtc)
    {
        ArgumentNullException.ThrowIfNull(question);
        EnsureCanModify(actor, currentUtc);

        if (question.TestId != Id)
            throw new ArgumentException("Question does not belong to this test.", nameof(question));

        _questions.Add(question);
    }

    public Question UpdateQuestionDetails(
        Guid questionId,
        QuestionDetails newDetails,
        User actor,
        DateTime currentUtc)
    {
        ArgumentNullException.ThrowIfNull(newDetails);
        EnsureCanModify(actor, currentUtc);

        var question = FindRequiredQuestion(questionId);
        question.UpdateDetails(newDetails);
        return question;
    }

    public Question RemoveQuestion(Guid questionId, User actor, DateTime currentUtc)
    {
        EnsureCanModify(actor, currentUtc);

        var question = FindRequiredQuestion(questionId);
        _questions.Remove(question);
        return question;
    }

    public void Archive(User actor, DateTime currentUtc)
    {
        ArgumentNullException.ThrowIfNull(actor);
        EnsureOwnerOrAdmin(actor);

        if (IsArchived)
            return;

        if (GetStatus(currentUtc) == TestStatus.Live)
            throw new TestAlreadyStartedException(Id);

        IsArchived = true;
    }

    private Question FindRequiredQuestion(Guid questionId)
    {
        return _questions.FirstOrDefault(question => question.Id == questionId)
            ?? throw new QuestionNotFoundException(questionId);
    }
}