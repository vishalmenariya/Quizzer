using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Services;
using Quizzer.Core.ValueObjects;
using Quizzer.Tests.TestDoubles;

namespace Quizzer.Tests.Services;

public sealed class TeacherTestServiceTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 23, 8, 0, 0, DateTimeKind.Utc);

    private readonly InMemoryTestRepository _tests = new();
    private readonly InMemoryTopicRepository _topics = new();
    private readonly InMemoryUserRepository _users = new();
    private readonly SpyAuditService _audit = new();
    private readonly FakeClock _clock = new(NowUtc);
    private readonly TeacherTestService _service;

    public TeacherTestServiceTests()
    {
        _service = new TeacherTestService(_tests, _topics, _users, _audit, _clock);
    }

    [Fact]
    public async Task CreateTopicAsync_ValidTopic_CreatesAndAudits()
    {
        var teacher = await TestDataFactory.SeedUserAsync(_users, "Test User", "teacher@quizzer.com", UserRole.Teacher, _clock.UtcNow);

        var topic = await _service.CreateTopicAsync(teacher.Id, "ASP.NET Core");

        Assert.Equal("ASP.NET CORE", topic.NormalizedName);
        Assert.Equal(AuditActions.TopicCreated, _audit.Recorded.Single().Event.Action);
    }

    [Fact]
    public async Task CreateTopicAsync_DuplicateCaseInsensitive_ThrowsDuplicateTopicException()
    {
        var teacher = await TestDataFactory.SeedUserAsync(_users, "Test User", "teacher@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        await _service.CreateTopicAsync(teacher.Id, "C#");

        await Assert.ThrowsAsync<DuplicateTopicException>(() =>
            _service.CreateTopicAsync(teacher.Id, "c#"));
    }

    [Fact]
    public async Task CreateTopicAsync_ByStudent_ThrowsUnauthorizedRoleException()
    {
        var student = await TestDataFactory.SeedUserAsync(_users, "Test User", "student@quizzer.com", UserRole.Student, _clock.UtcNow);

        await Assert.ThrowsAsync<UnauthorizedRoleException>(() =>
            _service.CreateTopicAsync(student.Id, "SQL"));
    }

    [Fact]
    public async Task CreateTopicAsync_DeactivatedActor_ThrowsAccountDeactivatedException()
    {
        var teacher = await TestDataFactory.SeedUserAsync(_users, "Test User", "teacher@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        teacher.Deactivate();

        await Assert.ThrowsAsync<AccountDeactivatedException>(() =>
            _service.CreateTopicAsync(teacher.Id, "SQL"));
    }

    [Fact]
    public async Task CreateTopicAsync_UnknownUser_ThrowsUserNotFoundException()
    {
        await Assert.ThrowsAsync<UserNotFoundException>(() =>
            _service.CreateTopicAsync(Guid.NewGuid(), "SQL"));
    }

    [Fact]
    public async Task CreateTestAsync_FutureSchedule_CreatesAndAudits()
    {
        var teacher = await TestDataFactory.SeedUserAsync(_users, "Test User", "teacher@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var schedule = TestDataFactory.CreateFutureSchedule(NowUtc, startInHours: 2, windowHours: 2, durationMinutes: 60);
        var request = new CreateTestRequest(new TestMetadata("SQL Fundamentals"), schedule);

        var test = await _service.CreateTestAsync(teacher.Id, request);

        Assert.Equal("SQL Fundamentals", test.Title);
        Assert.Equal(teacher.Id, test.CreatedByTeacherId);
        Assert.Equal(AuditActions.TestCreated, _audit.Recorded.Single().Event.Action);
    }

    [Fact]
    public async Task CreateTestAsync_StartedSchedule_ThrowsInvalidTestScheduleException()
    {
        var teacher = await TestDataFactory.SeedUserAsync(_users, "Test User", "teacher@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var schedule = new TestSchedule(new TimeWindow(NowUtc.AddMinutes(-10), NowUtc.AddHours(1)), 30, NowUtc.AddHours(-1));
        var request = new CreateTestRequest(new TestMetadata("Past Test"), schedule);

        await Assert.ThrowsAsync<InvalidTestScheduleException>(() =>
            _service.CreateTestAsync(teacher.Id, request));
    }

    [Fact]
    public async Task GetTestDetailsAsync_ByDifferentTeacher_ThrowsUnauthorizedTestAccessException()
    {
        var owner = await TestDataFactory.SeedUserAsync(_users, "Test User", "owner@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var otherTeacher = await TestDataFactory.SeedUserAsync(_users, "Test User", "other@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var test = await CreateFutureTestAsync(owner.Id);

        await Assert.ThrowsAsync<UnauthorizedTestAccessException>(() =>
            _service.GetTestDetailsAsync(actorId: otherTeacher.Id, testId: test.Id));
    }

    [Fact]
    public async Task UpdateTestMetadataAsync_ByAdmin_Succeeds()
    {
        var owner = await TestDataFactory.SeedUserAsync(_users, "Test User", "owner@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var admin = await TestDataFactory.SeedUserAsync(_users, "Test User", "admin@quizzer.com", UserRole.Admin, _clock.UtcNow);
        var test = await CreateFutureTestAsync(owner.Id);

        var request = new UpdateTestMetadataRequest(test.Id, new TestMetadata("Updated Title"));
        await _service.UpdateTestMetadataAsync(admin.Id, request);

        Assert.Equal("Updated Title", test.Title);
    }

    [Fact]
    public async Task UpdateTestMetadataAsync_ArchivedTest_ThrowsTestNotAvailableException()
    {
        var teacher = await TestDataFactory.SeedUserAsync(_users, "Test User", "teacher@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var test = await CreateFutureTestAsync(teacher.Id);
        await _service.ArchiveTestAsync(teacher.Id, test.Id);

        await Assert.ThrowsAsync<TestNotAvailableException>(() =>
            _service.UpdateTestMetadataAsync(teacher.Id, new UpdateTestMetadataRequest(test.Id, new TestMetadata("Renamed"))));
    }

    [Fact]
    public async Task AddManualQuestionAsync_ValidRequest_AddsQuestionAndOptions()
    {
        var teacher = await TestDataFactory.SeedUserAsync(_users, "Test User", "teacher@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var topic = await _service.CreateTopicAsync(teacher.Id, "C#");
        var test = await CreateFutureTestAsync(teacher.Id);

        var details = new QuestionDetails(topic.Id, "Which keyword prevents inheritance?", 2.5m);
        var options = new[]
        {
            new OptionInput("sealed", isCorrect: true),
            new OptionInput("virtual", isCorrect: false),
            new OptionInput("abstract", isCorrect: false)
        };

        var question = await _service.AddManualQuestionAsync(
            teacher.Id,
            new AddManualQuestionRequest(test.Id, details, options));

        Assert.False(question.IsAiGenerated);
        Assert.Equal(3, question.Options.Count);
        Assert.Single(test.Questions);
    }

    [Fact]
    public void AddManualQuestionRequest_MultipleCorrectOptions_ThrowsInvalidQuestionException()
    {
        var details = new QuestionDetails(Guid.NewGuid(), "Sample question?", 1m);
        var options = new[]
        {
            new OptionInput("A", isCorrect: true),
            new OptionInput("B", isCorrect: true)
        };

        Assert.Throws<InvalidQuestionException>(() =>
            new AddManualQuestionRequest(Guid.NewGuid(), details, options));
    }

    [Fact]
    public async Task AddManualQuestionAsync_AfterTestStarts_ThrowsTestAlreadyStartedException()
    {
        var teacher = await TestDataFactory.SeedUserAsync(_users, "Test User", "teacher@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var topic = await _service.CreateTopicAsync(teacher.Id, "C#");
        var test = await CreateFutureTestAsync(teacher.Id);
        _clock.AdvanceBy(TimeSpan.FromHours(3));

        var details = new QuestionDetails(topic.Id, "Late question?", 1m);
        var options = new[]
        {
            new OptionInput("Yes", isCorrect: true),
            new OptionInput("No", isCorrect: false)
        };

        await Assert.ThrowsAsync<TestAlreadyStartedException>(() =>
            _service.AddManualQuestionAsync(teacher.Id, new AddManualQuestionRequest(test.Id, details, options)));
    }

    [Fact]
    public async Task UpdateQuestionDetailsAsync_BeforeStart_UpdatesQuestion()
    {
        var teacher = await TestDataFactory.SeedUserAsync(_users, "Test User", "teacher@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var topic = await _service.CreateTopicAsync(teacher.Id, "SQL");
        var test = await CreateFutureTestAsync(teacher.Id);
        var question = await AddSampleQuestionAsync(teacher.Id, test.Id, topic.Id);

        var updatedDetails = new QuestionDetails(topic.Id, "What does SQL DISTINCT do?", 2m);
        await _service.UpdateQuestionDetailsAsync(
            teacher.Id,
            new UpdateQuestionRequest(test.Id, question.Id, updatedDetails));

        Assert.Equal("What does SQL DISTINCT do?", question.QuestionText);
        Assert.Equal(2m, question.Points);
    }

    [Fact]
    public async Task UpdateQuestionDetailsAsync_AfterTestStarts_ThrowsTestAlreadyStartedException()
    {
        var teacher = await TestDataFactory.SeedUserAsync(_users, "Test User", "teacher@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var topic = await _service.CreateTopicAsync(teacher.Id, "SQL");
        var test = await CreateFutureTestAsync(teacher.Id);
        var question = await AddSampleQuestionAsync(teacher.Id, test.Id, topic.Id);
        _clock.AdvanceBy(TimeSpan.FromHours(3));

        var updatedDetails = new QuestionDetails(topic.Id, "Updated late?", 2m);

        await Assert.ThrowsAsync<TestAlreadyStartedException>(() =>
            _service.UpdateQuestionDetailsAsync(
                teacher.Id,
                new UpdateQuestionRequest(test.Id, question.Id, updatedDetails)));
    }

    [Fact]
    public async Task RemoveQuestionAsync_BeforeStart_RemovesQuestion()
    {
        var teacher = await TestDataFactory.SeedUserAsync(_users, "Test User", "teacher@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var topic = await _service.CreateTopicAsync(teacher.Id, "SQL");
        var test = await CreateFutureTestAsync(teacher.Id);
        var question = await AddSampleQuestionAsync(teacher.Id, test.Id, topic.Id);

        await _service.RemoveQuestionAsync(teacher.Id, new RemoveQuestionRequest(test.Id, question.Id));

        Assert.Empty(test.Questions);
    }

    [Fact]
    public async Task ArchiveTestAsync_WhileLive_ThrowsTestAlreadyStartedException()
    {
        var teacher = await TestDataFactory.SeedUserAsync(_users, "Test User", "teacher@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var test = await CreateFutureTestAsync(teacher.Id);
        _clock.AdvanceBy(TimeSpan.FromHours(2.5));

        await Assert.ThrowsAsync<TestAlreadyStartedException>(() =>
            _service.ArchiveTestAsync(actorId: teacher.Id, testId: test.Id));
    }

    [Fact]
    public async Task ArchiveTestAsync_WhenScheduled_ArchivesAndHidesFromActiveList()
    {
        var teacher = await TestDataFactory.SeedUserAsync(_users, "Test User", "teacher@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var test = await CreateFutureTestAsync(teacher.Id);

        await _service.ArchiveTestAsync(actorId: teacher.Id, testId: test.Id);

        Assert.True(test.IsArchived);
        Assert.Empty(await _service.GetActiveTestsByTeacherAsync(teacher.Id));
        Assert.Single(await _service.GetAllTestsByTeacherAsync(teacher.Id));
    }

    [Fact]
    public async Task ArchiveTestAsync_WhenAlreadyArchived_IsIdempotentAndDoesNotAuditTwice()
    {
        var teacher = await TestDataFactory.SeedUserAsync(_users, "Test User", "teacher@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var test = await CreateFutureTestAsync(teacher.Id);
        await _service.ArchiveTestAsync(actorId: teacher.Id, testId: test.Id);
        var auditCountAfterFirstArchive = _audit.Recorded.Count;

        await _service.ArchiveTestAsync(actorId: teacher.Id, testId: test.Id);

        Assert.Equal(auditCountAfterFirstArchive, _audit.Recorded.Count);
    }

    [Fact]
    public async Task ArchiveTestAsync_AlreadyArchivedByUnauthorizedTeacher_ThrowsUnauthorizedTestAccessException()
    {
        var owner = await TestDataFactory.SeedUserAsync(_users, "Test User", "owner@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var otherTeacher = await TestDataFactory.SeedUserAsync(_users, "Test User", "other@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var test = await CreateFutureTestAsync(owner.Id);
        await _service.ArchiveTestAsync(actorId: owner.Id, testId: test.Id);

        await Assert.ThrowsAsync<UnauthorizedTestAccessException>(() =>
            _service.ArchiveTestAsync(actorId: otherTeacher.Id, testId: test.Id));
    }

    private Task<Test> CreateFutureTestAsync(Guid teacherId)
    {
        var schedule = TestDataFactory.CreateFutureSchedule(NowUtc, startInHours: 2, windowHours: 2, durationMinutes: 60);
        return _service.CreateTestAsync(teacherId, new CreateTestRequest(new TestMetadata("C# Basics"), schedule));
    }

    private Task<Question> AddSampleQuestionAsync(Guid teacherId, Guid testId, Guid topicId)
    {
        return _service.AddManualQuestionAsync(
            teacherId,
            new AddManualQuestionRequest(
                testId,
                new QuestionDetails(topicId, "What does DISTINCT do?", 1m),
                new[]
                {
                    new OptionInput("Removes duplicates", isCorrect: true),
                    new OptionInput("Sorts rows", isCorrect: false)
                }));
    }
}