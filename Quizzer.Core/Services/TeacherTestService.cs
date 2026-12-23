using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Services;

public sealed class TeacherTestService : ITeacherTestService
{
    private readonly ITestRepository _tests;
    private readonly ITopicRepository _topics;
    private readonly IUserRepository _users;
    private readonly IAuditService _audit;
    private readonly IClock _clock;

    // Constructor uses 5 DI-injected dependencies (distinct types wired by the container, not manual call-site arguments).
    public TeacherTestService(
        ITestRepository tests,
        ITopicRepository topics,
        IUserRepository users,
        IAuditService audit,
        IClock clock)
    {
        _tests = tests;
        _topics = topics;
        _users = users;
        _audit = audit;
        _clock = clock;
    }

    public async Task<Topic> CreateTopicAsync(string name, Guid actorId)
    {
        var actor = await FindAuthorizedActorAsync(actorId, "create topics");
        var normalizedName = Topic.Normalize(name);

        if (await _topics.ExistsByNormalizedNameAsync(normalizedName))
            throw new DuplicateTopicException(normalizedName);

        var topic = new Topic(name, _clock.UtcNow);
        await _topics.AddAsync(topic);

        await RecordAuditAsync(actor.Id, "TOPIC_CREATED", nameof(Topic), topic.Id, $"Name: {topic.Name}");
        return topic;
    }

    public Task<IReadOnlyList<Topic>> GetTopicsAsync()
    {
        return _topics.GetAllAsync();
    }

    public async Task<Test> CreateTestAsync(CreateTestRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var teacher = await FindAuthorizedActorAsync(request.TeacherId, "create tests");
        EnsureScheduleIsInFuture(request.Schedule, _clock.UtcNow);

        var test = new Test(request.Metadata, teacher.Id, request.Schedule, _clock.UtcNow);
        await _tests.AddAsync(test);

        await RecordAuditAsync(teacher.Id, "TEST_CREATED", nameof(Test), test.Id, $"Title: {test.Title}");
        return test;
    }

    public async Task<IReadOnlyList<Test>> GetTestsByTeacherAsync(Guid teacherId, bool includeArchived = false)
    {
        await FindAuthorizedActorAsync(teacherId, "view teacher tests");
        return await _tests.GetByTeacherIdAsync(teacherId, includeArchived);
    }

    public async Task<Test> GetTestDetailsAsync(Guid testId, Guid actorId)
    {
        EnsureNotEmpty(testId, nameof(testId));

        var actor = await FindAuthorizedActorAsync(actorId, "view test details");
        var test = await FindRequiredTestWithDetailsAsync(testId);
        EnsureOwnerOrAdmin(test, actor);

        return test;
    }

    public async Task UpdateTestMetadataAsync(UpdateTestMetadataRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var actor = await FindAuthorizedActorAsync(request.ActorId, "update tests");
        var test = await FindRequiredTestAsync(request.TestId);

        test.UpdateMetadata(request.Metadata, actor, _clock.UtcNow);
        await _tests.UpdateAsync(test);

        await RecordAuditAsync(actor.Id, "TEST_UPDATED", nameof(Test), test.Id, $"Title: {test.Title}");
    }

    public async Task RescheduleTestAsync(RescheduleTestRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var actor = await FindAuthorizedActorAsync(request.ActorId, "reschedule tests");
        var test = await FindRequiredTestAsync(request.TestId);
        var now = _clock.UtcNow;

        EnsureScheduleIsInFuture(request.NewSchedule, now);
        test.Reschedule(request.NewSchedule, actor, now);
        await _tests.UpdateAsync(test);

        await RecordAuditAsync(actor.Id, "TEST_RESCHEDULED", nameof(Test), test.Id, $"Title: {test.Title}");
    }

    public async Task ArchiveTestAsync(Guid testId, Guid actorId)
    {
        EnsureNotEmpty(testId, nameof(testId));

        var actor = await FindAuthorizedActorAsync(actorId, "archive tests");
        var test = await FindRequiredTestAsync(testId);
        EnsureOwnerOrAdmin(test, actor);

        if (test.GetStatus(_clock.UtcNow) == TestStatus.Live)
            throw new TestAlreadyStartedException(test.Id);

        if (test.IsArchived)
            return;

        test.Archive();
        await _tests.UpdateAsync(test);

        await RecordAuditAsync(actor.Id, "TEST_ARCHIVED", nameof(Test), test.Id, $"Title: {test.Title}");
    }

    public async Task<Question> AddManualQuestionAsync(AddManualQuestionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var actor = await FindAuthorizedActorAsync(request.ActorId, "add questions");
        var test = await FindRequiredTestWithDetailsAsync(request.TestId);
        await EnsureTopicExistsAsync(request.Details.TopicId);

        var question = BuildManualQuestion(test.Id, request.Details, request.Options);
        test.AddQuestion(question, actor, _clock.UtcNow);
        await _tests.AddQuestionAsync(question);

        await RecordAuditAsync(
            actor.Id,
            "QUESTION_ADDED",
            nameof(Question),
            question.Id,
            $"TestId: {test.Id}, Points: {question.Points}, Options: {question.Options.Count}");

        return question;
    }

    public async Task UpdateQuestionDetailsAsync(UpdateQuestionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var actor = await FindAuthorizedActorAsync(request.ActorId, "update questions");
        var test = await FindRequiredTestWithDetailsAsync(request.TestId);
        var now = _clock.UtcNow;

        EnsureOwnerOrAdmin(test, actor);
        EnsureNotStarted(test, now);
        await EnsureTopicExistsAsync(request.Details.TopicId);

        var question = FindRequiredQuestion(test, request.QuestionId);
        question.UpdateDetails(request.Details);
        await _tests.UpdateAsync(test);

        await RecordAuditAsync(
            actor.Id,
            "QUESTION_UPDATED",
            nameof(Question),
            question.Id,
            $"TestId: {test.Id}, Points: {question.Points}");
    }

    public async Task RemoveQuestionAsync(RemoveQuestionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var actor = await FindAuthorizedActorAsync(request.ActorId, "remove questions");
        var test = await FindRequiredTestWithDetailsAsync(request.TestId);
        var question = FindRequiredQuestion(test, request.QuestionId);

        test.RemoveQuestion(question.Id, actor, _clock.UtcNow);
        await _tests.RemoveQuestionAsync(question);

        await RecordAuditAsync(
            actor.Id,
            "QUESTION_REMOVED",
            nameof(Question),
            question.Id,
            $"TestId: {test.Id}");
    }

    private async Task<User> FindAuthorizedActorAsync(Guid actorId, string action)
    {
        EnsureNotEmpty(actorId, nameof(actorId));

        var actor = await _users.FindByIdAsync(actorId)
            ?? throw new InvalidCredentialsException();

        if (!actor.IsActive)
            throw new AccountDeactivatedException();

        if (actor.Role is not (UserRole.Teacher or UserRole.Admin))
            throw new UnauthorizedRoleException(actor.Role, action);

        return actor;
    }

    private async Task<Test> FindRequiredTestAsync(Guid testId)
    {
        return await _tests.FindByIdAsync(testId)
            ?? throw new TestNotFoundException(testId);
    }

    private async Task<Test> FindRequiredTestWithDetailsAsync(Guid testId)
    {
        return await _tests.FindByIdWithDetailsAsync(testId)
            ?? throw new TestNotFoundException(testId);
    }

    private async Task EnsureTopicExistsAsync(Guid topicId)
    {
        if (await _topics.FindByIdAsync(topicId) is null)
            throw new TopicNotFoundException(topicId);
    }

    private static Question BuildManualQuestion(
        Guid testId,
        QuestionDetails details,
        IReadOnlyList<OptionInput> options)
    {
        var question = Question.CreateManual(testId, details);
        foreach (var input in options)
        {
            var option = input.IsCorrect
                ? Option.CreateCorrect(question.Id, input.Text)
                : Option.CreateIncorrect(question.Id, input.Text);
            question.AddOption(option);
        }

        return question;
    }

    private static Question FindRequiredQuestion(Test test, Guid questionId)
    {
        return test.Questions.FirstOrDefault(q => q.Id == questionId)
            ?? throw new QuestionNotFoundException(questionId);
    }

    private static void EnsureOwnerOrAdmin(Test test, User actor)
    {
        var isOwner = actor.Id == test.CreatedByTeacherId;
        var isAdmin = actor.Role == UserRole.Admin;
        if (!isOwner && !isAdmin)
            throw new UnauthorizedTestAccessException(actor.Id, test.Id);
    }

    private static void EnsureNotStarted(Test test, DateTime currentUtc)
    {
        if (test.Schedule.HasStarted(currentUtc))
            throw new TestAlreadyStartedException(test.Id);
    }

    private static void EnsureScheduleIsInFuture(TestSchedule schedule, DateTime currentUtc)
    {
        if (schedule.HasStarted(currentUtc))
            throw new InvalidTestScheduleException("Test start time must be in the future.");
    }

    private static void EnsureNotEmpty(Guid id, string paramName)
    {
        if (id == Guid.Empty)
            throw new ArgumentException($"{paramName} cannot be empty.", paramName);
    }

    private Task RecordAuditAsync(
        Guid actorId,
        string action,
        string entityType,
        Guid entityId,
        string details)
    {
        var auditEvent = new AuditEvent(action, entityType, entityId, details);
        return _audit.RecordUserActionAsync(actorId, auditEvent);
    }
}