using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Services;
using Quizzer.Core.ValueObjects;
using Quizzer.Tests.TestDoubles;

namespace Quizzer.Tests.Services;

public sealed class AiQuestionServiceTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 25, 8, 0, 0, DateTimeKind.Utc);

    private readonly InMemoryTestRepository _tests = new();
    private readonly InMemoryTopicRepository _topics = new();
    private readonly InMemoryUserRepository _users = new();
    private readonly FakeAiQuestionGenerator _generator = new();
    private readonly SpyAuditService _audit = new();
    private readonly FakeClock _clock = new(NowUtc);
    private readonly AiQuestionService _service;

    public AiQuestionServiceTests()
    {
        _service = new AiQuestionService(_tests, _topics, _users, _generator, _audit, _clock);
    }

    [Fact]
    public async Task GenerateDraftsAsync_ValidRequest_CallsProviderWithTopicAndDoesNotPersistOrAudit()
    {
        var (teacher, test, topic) = await SeedTeacherTestAndTopicAsync();
        _generator.DraftsToReturn = [CreateValidDraft("What is LINQ?")];

        var request = new GenerateQuestionsRequest
        {
            TestId = test.Id,
            TopicId = topic.Id,
            Difficulty = QuestionDifficulty.Hard,
            Count = 1,
            PointsPerQuestion = 2m,
            FocusArea = "GroupBy"
        };

        var drafts = await _service.GenerateDraftsAsync(teacher.Id, request);

        Assert.Single(drafts);
        Assert.Equal("C#", _generator.LastPrompt?.TopicName);
        Assert.Equal(QuestionDifficulty.Hard, _generator.LastPrompt?.Difficulty);
        Assert.Equal("GroupBy", _generator.LastPrompt?.FocusArea);
        Assert.Empty(test.Questions);
        Assert.Empty(_audit.Recorded);
    }

    [Fact]
    public async Task GenerateDraftsAsync_ByStudent_ThrowsUnauthorizedRoleException()
    {
        var (_, test, topic) = await SeedTeacherTestAndTopicAsync();
        var student = await SeedUserAsync("Student One", "student@quizzer.com", UserRole.Student);

        var request = BuildGenerateRequest(test.Id, topic.Id);

        await Assert.ThrowsAsync<UnauthorizedRoleException>(() =>
            _service.GenerateDraftsAsync(student.Id, request));
        Assert.Equal(0, _generator.CallCount);
    }

    [Fact]
    public async Task GenerateDraftsAsync_ByDifferentTeacher_ThrowsUnauthorizedTestAccessException()
    {
        var (_, test, topic) = await SeedTeacherTestAndTopicAsync();
        var otherTeacher = await SeedUserAsync("Other Teacher", "other@quizzer.com", UserRole.Teacher);

        await Assert.ThrowsAsync<UnauthorizedTestAccessException>(() =>
            _service.GenerateDraftsAsync(otherTeacher.Id, BuildGenerateRequest(test.Id, topic.Id)));
        Assert.Equal(0, _generator.CallCount);
    }

    [Fact]
    public async Task GenerateDraftsAsync_AfterTestStarts_ThrowsTestAlreadyStartedException()
    {
        var (teacher, test, topic) = await SeedTeacherTestAndTopicAsync();
        _clock.AdvanceBy(TimeSpan.FromHours(2));

        await Assert.ThrowsAsync<TestAlreadyStartedException>(() =>
            _service.GenerateDraftsAsync(teacher.Id, BuildGenerateRequest(test.Id, topic.Id)));
        Assert.Equal(0, _generator.CallCount);
    }

    [Fact]
    public async Task GenerateDraftsAsync_ArchivedTest_ThrowsTestNotAvailableException()
    {
        var (teacher, test, topic) = await SeedTeacherTestAndTopicAsync();
        test.Archive(teacher, _clock.UtcNow);

        await Assert.ThrowsAsync<TestNotAvailableException>(() =>
            _service.GenerateDraftsAsync(teacher.Id, BuildGenerateRequest(test.Id, topic.Id)));
        Assert.Equal(0, _generator.CallCount);
    }

    [Fact]
    public async Task GenerateDraftsAsync_MissingTopic_ThrowsTopicNotFoundException()
    {
        var (teacher, test, _) = await SeedTeacherTestAndTopicAsync();

        await Assert.ThrowsAsync<TopicNotFoundException>(() =>
            _service.GenerateDraftsAsync(teacher.Id, BuildGenerateRequest(test.Id, Guid.NewGuid())));
        Assert.Equal(0, _generator.CallCount);
    }

    [Fact]
    public async Task GenerateDraftsAsync_MultipleCorrectOptions_ThrowsAiGenerationFailedException()
    {
        var (teacher, test, topic) = await SeedTeacherTestAndTopicAsync();
        _generator.DraftsToReturn =
        [
            new GeneratedQuestionDraft("Bad question?",
            [
                new GeneratedOptionDraft("Option A", true),
                new GeneratedOptionDraft("Option B", true)
            ])
        ];

        await Assert.ThrowsAsync<AiGenerationFailedException>(() =>
            _service.GenerateDraftsAsync(teacher.Id, BuildGenerateRequest(test.Id, topic.Id)));
    }

    [Fact]
    public async Task GenerateDraftsAsync_DuplicateOptions_ThrowsAiGenerationFailedException()
    {
        var (teacher, test, topic) = await SeedTeacherTestAndTopicAsync();
        _generator.DraftsToReturn =
        [
            new GeneratedQuestionDraft("Dup options?",
            [
                new GeneratedOptionDraft("Same", true),
                new GeneratedOptionDraft("same", false)
            ])
        ];

        await Assert.ThrowsAsync<AiGenerationFailedException>(() =>
            _service.GenerateDraftsAsync(teacher.Id, BuildGenerateRequest(test.Id, topic.Id)));
    }

    [Fact]
    public async Task GenerateDraftsAsync_EmptyBatch_ThrowsAiGenerationFailedException()
    {
        var (teacher, test, topic) = await SeedTeacherTestAndTopicAsync();
        _generator.DraftsToReturn = [];

        await Assert.ThrowsAsync<AiGenerationFailedException>(() =>
            _service.GenerateDraftsAsync(teacher.Id, BuildGenerateRequest(test.Id, topic.Id)));
    }

    [Fact]
    public async Task SaveDraftsAsync_ValidDrafts_PersistsAsAiGeneratedAndAudits()
    {
        var (teacher, test, topic) = await SeedTeacherTestAndTopicAsync();
        var request = new SaveAiQuestionsRequest
        {
            TestId = test.Id,
            TopicId = topic.Id,
            PointsPerQuestion = 2.5m,
            Drafts =
            [
                CreateValidDraft("Question 1?"),
                CreateValidDraft("Question 2?")
            ]
        };

        var saved = await _service.SaveDraftsAsync(teacher.Id, request);

        Assert.Equal(2, saved.Count);
        Assert.Equal(2, test.Questions.Count);
        Assert.All(saved, q =>
        {
            Assert.True(q.IsAiGenerated);
            Assert.Equal(2.5m, q.Points);
            Assert.Equal(topic.Id, q.TopicId);
            Assert.Single(q.Options, o => o.IsCorrect);
        });
        Assert.Equal(AuditActions.AiQuestionsGenerated, _audit.Recorded.Single().Event.Action);
    }

    [Fact]
    public async Task SaveDraftsAsync_AfterTestStartsWhileReviewing_ThrowsTestAlreadyStartedException()
    {
        var (teacher, test, topic) = await SeedTeacherTestAndTopicAsync();
        _clock.AdvanceBy(TimeSpan.FromHours(2));

        var request = new SaveAiQuestionsRequest
        {
            TestId = test.Id,
            TopicId = topic.Id,
            PointsPerQuestion = 1m,
            Drafts = [CreateValidDraft("Late AI question?")]
        };

        await Assert.ThrowsAsync<TestAlreadyStartedException>(() =>
            _service.SaveDraftsAsync(teacher.Id, request));
        Assert.Empty(test.Questions);
    }

    [Fact]
    public async Task SaveDraftsAsync_EmptyDrafts_ThrowsInvalidQuestionException()
    {
        var (teacher, test, topic) = await SeedTeacherTestAndTopicAsync();
        var request = new SaveAiQuestionsRequest
        {
            TestId = test.Id,
            TopicId = topic.Id,
            PointsPerQuestion = 1m,
            Drafts = []
        };

        await Assert.ThrowsAsync<InvalidQuestionException>(() =>
            _service.SaveDraftsAsync(teacher.Id, request));
    }

    private async Task<(User Teacher, Test Test, Topic Topic)> SeedTeacherTestAndTopicAsync()
    {
        var teacher = await SeedUserAsync("Teacher One", "teacher@quizzer.com", UserRole.Teacher);
        var topic = new Topic("C#", _clock.UtcNow);
        await _topics.AddAsync(topic);

        var schedule = new TestSchedule(new TimeWindow(NowUtc.AddHours(1), NowUtc.AddHours(2)), 30, _clock.UtcNow);
        var test = new Test(new TestMetadata("C# Quiz"), teacher.Id, schedule, _clock.UtcNow);
        await _tests.AddAsync(test);

        return (teacher, test, topic);
    }

    private async Task<User> SeedUserAsync(string name, string email, UserRole role)
    {
        var user = new User(new UserRegistration(name, email, "HASH:Pass@123", role), _clock.UtcNow);
        await _users.AddAsync(user);
        return user;
    }

    private static GenerateQuestionsRequest BuildGenerateRequest(Guid testId, Guid topicId) => new()
    {
        TestId = testId,
        TopicId = topicId,
        Difficulty = QuestionDifficulty.Medium,
        Count = 2,
        PointsPerQuestion = 1m
    };

    private static GeneratedQuestionDraft CreateValidDraft(string text) => new(
        text,
        [
            new GeneratedOptionDraft("Correct answer", true),
            new GeneratedOptionDraft("Distractor A", false),
            new GeneratedOptionDraft("Distractor B", false),
            new GeneratedOptionDraft("Distractor C", false)
        ]);

    [Fact]
    public async Task GenerateDraftsAsync_ByAdminOnOtherTeachersTest_Succeeds()
    {
        var (_, test, topic) = await SeedTeacherTestAndTopicAsync();
        var admin = await SeedUserAsync("Admin", "admin@quizzer.com", UserRole.Admin);
        _generator.DraftsToReturn = [CreateValidDraft("Q1?"), CreateValidDraft("Q2?")];

        var drafts = await _service.GenerateDraftsAsync(admin.Id, BuildGenerateRequest(test.Id, topic.Id));

        Assert.Equal(2, drafts.Count);
    }

    [Fact]
    public async Task GenerateDraftsAsync_CountMismatch_ThrowsAiGenerationFailedException()
    {
        var (teacher, test, topic) = await SeedTeacherTestAndTopicAsync();
        _generator.DraftsToReturn = [CreateValidDraft("Only one question?")];

        var ex = await Assert.ThrowsAsync<AiGenerationFailedException>(() =>
            _service.GenerateDraftsAsync(teacher.Id, BuildGenerateRequest(test.Id, topic.Id)));

        Assert.Contains("Expected 2", ex.Message);
    }

    [Fact]
    public async Task GenerateDraftsAsync_TooManyOptions_ThrowsAiGenerationFailedException()
    {
        var (teacher, test, topic) = await SeedTeacherTestAndTopicAsync();
        _generator.DraftsToReturn =
        [
            new GeneratedQuestionDraft("Too many options?",
            [
                new GeneratedOptionDraft("Opt 1", true),
                new GeneratedOptionDraft("Opt 2", false),
                new GeneratedOptionDraft("Opt 3", false),
                new GeneratedOptionDraft("Opt 4", false),
                new GeneratedOptionDraft("Opt 5", false),
                new GeneratedOptionDraft("Opt 6", false),
                new GeneratedOptionDraft("Opt 7", false)
            ])
        ];

        await Assert.ThrowsAsync<AiGenerationFailedException>(() =>
            _service.GenerateDraftsAsync(teacher.Id, BuildGenerateRequest(test.Id, topic.Id)));
    }

    [Fact]
    public async Task GenerateDraftsAsync_EmptyQuestionText_ThrowsAiGenerationFailedException()
    {
        var (teacher, test, topic) = await SeedTeacherTestAndTopicAsync();
        _generator.DraftsToReturn = [CreateValidDraft("   ")];

        await Assert.ThrowsAsync<AiGenerationFailedException>(() =>
            _service.GenerateDraftsAsync(teacher.Id, BuildGenerateRequest(test.Id, topic.Id)));
    }

    [Fact]
    public async Task GenerateDraftsAsync_DeactivatedStaff_ThrowsAccountDeactivatedException()
    {
        var (teacher, test, topic) = await SeedTeacherTestAndTopicAsync();
        teacher.Deactivate();

        await Assert.ThrowsAsync<AccountDeactivatedException>(() =>
            _service.GenerateDraftsAsync(teacher.Id, BuildGenerateRequest(test.Id, topic.Id)));
        Assert.Equal(0, _generator.CallCount);
    }
}