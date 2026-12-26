using Quizzer.Core.Common;
using Quizzer.Core.Entities;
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

    public async Task<Topic> CreateTopicAsync(Guid actorId, string name)
    {
        var actor = await ServiceGuards.FindAuthorizedStaffAsync(_users, actorId, "create topics");
        var normalizedName = Topic.Normalize(name);

        if (await _topics.ExistsByNormalizedNameAsync(normalizedName))
            throw new DuplicateTopicException(normalizedName);

        var topic = new Topic(name, _clock.UtcNow);
        await _topics.AddAsync(topic);

        await _audit.RecordUserActionAsync(
            actor.Id,
            new AuditEvent(AuditActions.TopicCreated, nameof(Topic), topic.Id, $"Name: {topic.Name}"));

        return topic;
    }

    public Task<IReadOnlyList<Topic>> GetTopicsAsync()
    {
        return _topics.GetAllAsync();
    }

    public async Task<Test> CreateTestAsync(Guid actorId, CreateTestRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var teacher = await ServiceGuards.FindAuthorizedStaffAsync(_users, actorId, "create tests");
        EnsureScheduleIsInFuture(request.Schedule, _clock.UtcNow);

        var test = new Test(request.Metadata, teacher.Id, request.Schedule, _clock.UtcNow);
        await _tests.AddAsync(test);

        await _audit.RecordUserActionAsync(
            teacher.Id,
            new AuditEvent(AuditActions.TestCreated, nameof(Test), test.Id, $"Title: {test.Title}"));

        return test;
    }

    public async Task<IReadOnlyList<Test>> GetActiveTestsByTeacherAsync(Guid teacherId)
    {
        await ServiceGuards.FindAuthorizedStaffAsync(_users, teacherId, "view teacher tests");
        return await _tests.GetActiveByTeacherIdAsync(teacherId);
    }

    public async Task<IReadOnlyList<Test>> GetAllTestsByTeacherAsync(Guid teacherId)
    {
        await ServiceGuards.FindAuthorizedStaffAsync(_users, teacherId, "view teacher tests");
        return await _tests.GetAllByTeacherIdAsync(teacherId);
    }

    public async Task<Test> GetTestDetailsAsync(Guid actorId, Guid testId)
    {
        ServiceGuards.EnsureNotEmpty(testId, "Test ID", nameof(testId));

        var actor = await ServiceGuards.FindAuthorizedStaffAsync(_users, actorId, "view test details");
        var test = await FindRequiredTestWithDetailsAsync(testId);
        test.EnsureCanViewDetails(actor);

        return test;
    }

    public async Task UpdateTestMetadataAsync(Guid actorId, UpdateTestMetadataRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var actor = await ServiceGuards.FindAuthorizedStaffAsync(_users, actorId, "update tests");
        var test = await FindRequiredTestAsync(request.TestId);

        test.UpdateMetadata(request.Metadata, actor, _clock.UtcNow);
        await _tests.UpdateAsync(test);

        await _audit.RecordUserActionAsync(
            actor.Id,
            new AuditEvent(AuditActions.TestUpdated, nameof(Test), test.Id, $"Title: {test.Title}"));
    }

    public async Task RescheduleTestAsync(Guid actorId, RescheduleTestRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var actor = await ServiceGuards.FindAuthorizedStaffAsync(_users, actorId, "reschedule tests");
        var test = await FindRequiredTestAsync(request.TestId);
        var now = _clock.UtcNow;

        EnsureScheduleIsInFuture(request.NewSchedule, now);
        test.Reschedule(request.NewSchedule, actor, now);
        await _tests.UpdateAsync(test);

        await _audit.RecordUserActionAsync(
            actor.Id,
            new AuditEvent(AuditActions.TestRescheduled, nameof(Test), test.Id, $"Title: {test.Title}"));
    }

    public async Task ArchiveTestAsync(Guid actorId, Guid testId)
    {
        ServiceGuards.EnsureNotEmpty(testId, "Test ID", nameof(testId));

        var actor = await ServiceGuards.FindAuthorizedStaffAsync(_users, actorId, "archive tests");
        var test = await FindRequiredTestAsync(testId);

        var wasArchived = test.IsArchived;
        test.Archive(actor, _clock.UtcNow);
        if (wasArchived)
            return;

        await _tests.UpdateAsync(test);

        await _audit.RecordUserActionAsync(
            actor.Id,
            new AuditEvent(AuditActions.TestArchived, nameof(Test), test.Id, $"Title: {test.Title}"));
    }

    public async Task<Question> AddManualQuestionAsync(Guid actorId, AddManualQuestionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var actor = await ServiceGuards.FindAuthorizedStaffAsync(_users, actorId, "add questions");
        var test = await FindRequiredTestWithDetailsAsync(request.TestId);
        await EnsureTopicExistsAsync(request.Details.TopicId);

        var question = BuildManualQuestion(test.Id, request.Details, request.Options);
        test.AddQuestion(question, actor, _clock.UtcNow);
        await _tests.AddQuestionAsync(question);

        await _audit.RecordUserActionAsync(
            actor.Id,
            new AuditEvent(
                AuditActions.QuestionAdded,
                nameof(Question),
                question.Id,
                $"TestId: {test.Id}, Points: {question.Points}, Options: {question.Options.Count}"));

        return question;
    }

    public async Task UpdateQuestionDetailsAsync(Guid actorId, UpdateQuestionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var actor = await ServiceGuards.FindAuthorizedStaffAsync(_users, actorId, "update questions");
        var test = await FindRequiredTestWithDetailsAsync(request.TestId);
        await EnsureTopicExistsAsync(request.Details.TopicId);

        var question = test.UpdateQuestionDetails(
            request.QuestionId,
            request.Details,
            actor,
            _clock.UtcNow);

        await _tests.UpdateAsync(test);

        await _audit.RecordUserActionAsync(
            actor.Id,
            new AuditEvent(
                AuditActions.QuestionUpdated,
                nameof(Question),
                question.Id,
                $"TestId: {test.Id}, Points: {question.Points}"));
    }

    public async Task RemoveQuestionAsync(Guid actorId, RemoveQuestionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var actor = await ServiceGuards.FindAuthorizedStaffAsync(_users, actorId, "remove questions");
        var test = await FindRequiredTestWithDetailsAsync(request.TestId);

        var removedQuestion = test.RemoveQuestion(request.QuestionId, actor, _clock.UtcNow);
        await _tests.RemoveQuestionAsync(removedQuestion);

        await _audit.RecordUserActionAsync(
            actor.Id,
            new AuditEvent(AuditActions.QuestionRemoved, nameof(Question), removedQuestion.Id, $"TestId: {test.Id}"));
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

    private static void EnsureScheduleIsInFuture(TestSchedule schedule, DateTime currentUtc)
    {
        if (schedule.HasStarted(currentUtc))
            throw new InvalidTestScheduleException("Test start time must be in the future.");
    }
}