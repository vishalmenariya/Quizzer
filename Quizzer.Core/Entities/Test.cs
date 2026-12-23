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

        if (teacherId == Guid.Empty)
            throw new ArgumentException("Teacher ID cannot be empty.", nameof(teacherId));

        Id = Guid.NewGuid();
        Title = metadata.Title;
        Description = metadata.Description;
        CreatedByTeacherId = teacherId;
        Schedule = schedule;
        CreatedAtUtc = createdAtUtc;
    }

    public TestStatus GetStatus(DateTime currentUtc) => Schedule.DetermineStatusAt(currentUtc);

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

        _questions.Add(question);
    }

    public void RemoveQuestion(Guid questionId, User actor, DateTime currentUtc)
    {
        EnsureCanModify(actor, currentUtc);

        var question = _questions.FirstOrDefault(q => q.Id == questionId)
            ?? throw new QuestionNotFoundException(questionId);

        _questions.Remove(question);
    }

    public void Archive()
    {
        IsArchived = true;
    }

    private void EnsureCanModify(User actor, DateTime currentUtc)
    {
        ArgumentNullException.ThrowIfNull(actor);
        EnsureAuthorizedToModify(actor);
        EnsureNotStarted(currentUtc);
    }

    private void EnsureAuthorizedToModify(User actor)
    {
        bool isCreator = actor.Id == CreatedByTeacherId;
        bool isAdmin = actor.Role == UserRole.Admin;

        if (!isCreator && !isAdmin)
            throw new UnauthorizedTestAccessException(actor.Id, Id);
    }

    private void EnsureNotStarted(DateTime currentUtc)
    {
        if (Schedule.HasStarted(currentUtc))
            throw new TestAlreadyStartedException(Id);
    }
}