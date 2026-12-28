using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Services;
using Quizzer.Core.ValueObjects;
using Quizzer.Tests.TestDoubles;

namespace Quizzer.Tests.Services;

public sealed class StudentTestServiceTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 23, 8, 0, 0, DateTimeKind.Utc);

    private readonly InMemoryTestRepository _tests = new();
    private readonly InMemoryTestAttemptRepository _attempts;
    private readonly InMemoryUserRepository _users = new();
    private readonly SpyAuditService _audit = new();
    private readonly FakeClock _clock = new(NowUtc);
    private readonly StudentTestService _service;

    public StudentTestServiceTests()
    {
        _attempts = new InMemoryTestAttemptRepository(_tests);
        _service = new StudentTestService(_tests, _attempts, _users, _audit, _clock);
    }

    [Fact]
    public async Task StartOrResumeAttemptAsync_LiveTest_CreatesAttemptAndAudits()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var test = await SeedTestWithQuestionsAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _service.StartOrResumeAttemptAsync(studentId: student.Id, testId: test.Id);

        Assert.Equal(AttemptStatus.InProgress, session.Attempt.Status);
        Assert.Equal(2, session.Questions.Count);
        Assert.Equal(NowUtc.AddHours(1).AddMinutes(30), session.EffectiveDeadlineUtc);
        Assert.Equal(AuditActions.AttemptStarted, _audit.Recorded.Single().Event.Action);
    }

    [Fact]
    public async Task StartOrResumeAttemptAsync_ScheduledTest_ThrowsTestNotLiveException()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var test = await SeedTestWithQuestionsAsync(teacher);

        await Assert.ThrowsAsync<TestNotLiveException>(() =>
            _service.StartOrResumeAttemptAsync(studentId: student.Id, testId: test.Id));
    }

    [Fact]
    public async Task StartOrResumeAttemptAsync_CompletedTest_ThrowsTestNotLiveException()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var test = await SeedTestWithQuestionsAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(3));

        await Assert.ThrowsAsync<TestNotLiveException>(() =>
            _service.StartOrResumeAttemptAsync(studentId: student.Id, testId: test.Id));
    }

    [Fact]
    public async Task StartOrResumeAttemptAsync_ByTeacher_ThrowsUnauthorizedRoleException()
    {
        var (teacher, _) = await SeedTeacherAndStudentAsync();
        var test = await SeedTestWithQuestionsAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        await Assert.ThrowsAsync<UnauthorizedRoleException>(() =>
            _service.StartOrResumeAttemptAsync(studentId: teacher.Id, testId: test.Id));
    }

    [Fact]
    public async Task StartOrResumeAttemptAsync_UnknownUser_ThrowsUserNotFoundException()
    {
        var (teacher, _) = await SeedTeacherAndStudentAsync();
        var test = await SeedTestWithQuestionsAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        await Assert.ThrowsAsync<UserNotFoundException>(() =>
            _service.StartOrResumeAttemptAsync(studentId: Guid.NewGuid(), testId: test.Id));
    }

    [Fact]
    public async Task StartOrResumeAttemptAsync_EmptyTest_ThrowsTestNotAvailableException()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var test = TestDataFactory.CreateScheduledTest(teacher.Id, "Empty Test", NowUtc);
        await _tests.AddAsync(test);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        await Assert.ThrowsAsync<TestNotAvailableException>(() =>
            _service.StartOrResumeAttemptAsync(studentId: student.Id, testId: test.Id));
    }

    [Fact]
    public async Task StartOrResumeAttemptAsync_ArchivedTest_ThrowsTestNotAvailableException()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var test = await SeedTestWithQuestionsAsync(teacher);
        test.Archive(teacher, _clock.UtcNow);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        await Assert.ThrowsAsync<TestNotAvailableException>(() =>
            _service.StartOrResumeAttemptAsync(studentId: student.Id, testId: test.Id));
    }

    [Fact]
    public async Task SaveAndSubmitAsync_ValidSelections_CalculatesExactScore()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var test = await SeedTestWithQuestionsAsync(teacher);
        var firstQuestion = test.Questions.First(question => question.Points == 2m);
        var secondQuestion = test.Questions.First(question => question.Points == 3m);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _service.StartOrResumeAttemptAsync(studentId: student.Id, testId: test.Id);
        await _service.SaveAnswerAsync(
            student.Id,
            new SaveAnswerRequest(session.Attempt.Id, firstQuestion.Id, firstQuestion.Options.First(option => option.IsCorrect).Id));
        await _service.SaveAnswerAsync(
            student.Id,
            new SaveAnswerRequest(session.Attempt.Id, secondQuestion.Id, secondQuestion.Options.First(option => !option.IsCorrect).Id));

        // Change secondQuestion answer to correct before submitting.
        await _service.SaveAnswerAsync(
            student.Id,
            new SaveAnswerRequest(session.Attempt.Id, secondQuestion.Id, secondQuestion.Options.First(option => option.IsCorrect).Id));

        var summary = await _service.SubmitAttemptAsync(studentId: student.Id, attemptId: session.Attempt.Id);

        Assert.Equal(AttemptStatus.Submitted, summary.Status);
        Assert.Equal(5m, summary.Score);
        Assert.Equal(5m, summary.TotalPoints);
        Assert.Equal(2, summary.AnsweredCount);
    }

    [Fact]
    public async Task SaveAnswerAsync_OptionFromDifferentQuestion_ThrowsInvalidOptionException()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var test = await SeedTestWithQuestionsAsync(teacher);
        var firstQuestion = test.Questions.ElementAt(0);
        var secondQuestion = test.Questions.ElementAt(1);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _service.StartOrResumeAttemptAsync(studentId: student.Id, testId: test.Id);

        await Assert.ThrowsAsync<InvalidOptionException>(() =>
            _service.SaveAnswerAsync(
                student.Id,
                new SaveAnswerRequest(session.Attempt.Id, firstQuestion.Id, secondQuestion.Options.First().Id)));
    }

    [Fact]
    public async Task SaveAnswerAsync_AfterDeadline_AutoSubmitsWithoutLateAnswer()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var test = await SeedTestWithQuestionsAsync(teacher);
        var firstQuestion = test.Questions.First(question => question.Points == 2m);
        var secondQuestion = test.Questions.First(question => question.Points == 3m);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _service.StartOrResumeAttemptAsync(studentId: student.Id, testId: test.Id);
        await _service.SaveAnswerAsync(
            student.Id,
            new SaveAnswerRequest(session.Attempt.Id, firstQuestion.Id, firstQuestion.Options.First(option => option.IsCorrect).Id));

        // Advance past the 30-minute duration deadline.
        _clock.AdvanceBy(TimeSpan.FromMinutes(35));

        await Assert.ThrowsAsync<AttemptExpiredException>(() =>
            _service.SaveAnswerAsync(
                student.Id,
                new SaveAnswerRequest(session.Attempt.Id, secondQuestion.Id, secondQuestion.Options.First(option => option.IsCorrect).Id)));

        Assert.Equal(AttemptStatus.AutoSubmitted, session.Attempt.Status);
        Assert.Equal(2m, session.Attempt.Score);
        Assert.Equal(NowUtc.AddHours(1).AddMinutes(30), session.Attempt.SubmittedAtUtc);
    }

    [Fact]
    public async Task StartOrResumeAttemptAsync_CappedByWindowEnd_AutoSubmitsAtEndTime()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var test = await SeedTestWithQuestionsAsync(teacher);
        var firstQuestion = test.Questions.First(question => question.Points == 2m);

        // Start 10 minutes before window end (EndTimeUtc = NowUtc + 2h).
        _clock.AdvanceBy(TimeSpan.FromMinutes(110));
        var session = await _service.StartOrResumeAttemptAsync(studentId: student.Id, testId: test.Id);
        Assert.Equal(NowUtc.AddHours(2), session.EffectiveDeadlineUtc);

        await _service.SaveAnswerAsync(
            student.Id,
            new SaveAnswerRequest(session.Attempt.Id, firstQuestion.Id, firstQuestion.Options.First(option => option.IsCorrect).Id));

        // Advance past window end even though DurationMinutes is 30.
        _clock.AdvanceBy(TimeSpan.FromMinutes(15));
        var resumedSession = await _service.StartOrResumeAttemptAsync(studentId: student.Id, testId: test.Id);

        Assert.Equal(AttemptStatus.AutoSubmitted, resumedSession.Attempt.Status);
        Assert.Equal(2m, resumedSession.Attempt.Score);
        Assert.Equal(NowUtc.AddHours(2), resumedSession.Attempt.SubmittedAtUtc);
    }

    [Fact]
    public async Task StartOrResumeAttemptAsync_AfterSubmitted_ThrowsDuplicateAttemptException()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var test = await SeedTestWithQuestionsAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _service.StartOrResumeAttemptAsync(studentId: student.Id, testId: test.Id);
        await _service.SubmitAttemptAsync(studentId: student.Id, attemptId: session.Attempt.Id);

        await Assert.ThrowsAsync<DuplicateAttemptException>(() =>
            _service.StartOrResumeAttemptAsync(studentId: student.Id, testId: test.Id));
    }

    [Fact]
    public async Task SubmitAttemptAsync_ByDifferentStudent_ThrowsUnauthorizedAttemptAccessException()
    {
        var (teacher, student1) = await SeedTeacherAndStudentAsync();
        var student2 = await TestDataFactory.SeedUserAsync(_users, "Student Two", "s2@quizzer.com", UserRole.Student, _clock.UtcNow);

        var test = await SeedTestWithQuestionsAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));
        var session = await _service.StartOrResumeAttemptAsync(studentId: student1.Id, testId: test.Id);

        await Assert.ThrowsAsync<UnauthorizedAttemptAccessException>(() =>
            _service.SubmitAttemptAsync(studentId: student2.Id, attemptId: session.Attempt.Id));
    }

    [Fact]
    public async Task GetAvailableTestsAsync_SyncsExpiredAttemptAndReturnsLiveAndScheduledOnly()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var completedTest = await SeedTestWithQuestionsAsync(
            teacher,
            new TestSchedule(new TimeWindow(NowUtc.AddMinutes(10), NowUtc.AddMinutes(40)), 15, _clock.UtcNow),
            title: "Completed Quiz");
        var liveTest = await SeedTestWithQuestionsAsync(
            teacher,
            TestDataFactory.CreateFutureSchedule(NowUtc),
            title: "Live Quiz");
        var scheduledTest = await SeedTestWithQuestionsAsync(
            teacher,
            TestDataFactory.CreateFutureSchedule(NowUtc, startInHours: 3),
            title: "Scheduled Quiz");

        _clock.AdvanceBy(TimeSpan.FromHours(1));
        var session = await _service.StartOrResumeAttemptAsync(studentId: student.Id, testId: liveTest.Id);
        _clock.AdvanceBy(TimeSpan.FromMinutes(35));

        var testListings = await _service.GetAvailableTestsAsync(student.Id);

        Assert.DoesNotContain(testListings, listing => listing.TestId == completedTest.Id);
        Assert.Equal(2, testListings.Count);
        Assert.Equal(liveTest.Id, testListings[0].TestId);
        Assert.Equal(AttemptStatus.AutoSubmitted, testListings[0].AttemptStatus);
        Assert.Equal(AttemptStatus.AutoSubmitted, session.Attempt.Status);
        Assert.Equal(scheduledTest.Id, testListings[1].TestId);
        Assert.Null(testListings[1].AttemptStatus);
    }

    [Fact]
    public async Task GetAvailableTestsAsync_DeactivatedStudent_ThrowsAccountDeactivatedException()
    {
        var (_, student) = await SeedTeacherAndStudentAsync();
        student.Deactivate();

        await Assert.ThrowsAsync<AccountDeactivatedException>(() =>
            _service.GetAvailableTestsAsync(student.Id));
    }

    [Fact]
    public async Task GetStudentAttemptsAsync_ReturnsAutoSubmittedSummaryAfterDeadline()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var test = await SeedTestWithQuestionsAsync(teacher);
        var firstQuestion = test.Questions.First(question => question.Points == 2m);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _service.StartOrResumeAttemptAsync(studentId: student.Id, testId: test.Id);
        await _service.SaveAnswerAsync(
            student.Id,
            new SaveAnswerRequest(session.Attempt.Id, firstQuestion.Id, firstQuestion.Options.First(option => option.IsCorrect).Id));

        _clock.AdvanceBy(TimeSpan.FromMinutes(40));
        var attemptSummaries = await _service.GetStudentAttemptsAsync(student.Id);

        var summary = Assert.Single(attemptSummaries);
        Assert.Equal(AttemptStatus.AutoSubmitted, summary.Status);
        Assert.Equal(2m, summary.Score);
        Assert.Equal(5m, summary.TotalPoints);
        Assert.Equal(1, summary.AnsweredCount);
    }

    [Fact]
    public async Task AutoSubmitExpiredAttemptsAsync_FinalizesOverdueAttemptAndReturnsCount()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var test = await SeedTestWithQuestionsAsync(teacher);
        _clock.AdvanceBy(TimeSpan.FromHours(1));
        await _service.StartOrResumeAttemptAsync(studentId: student.Id, testId: test.Id);

        _clock.AdvanceBy(TimeSpan.FromMinutes(31));
        var firstPassCount = await _service.AutoSubmitExpiredAttemptsAsync(student.Id);
        var secondPassCount = await _service.AutoSubmitExpiredAttemptsAsync(student.Id);

        Assert.Equal(1, firstPassCount);
        Assert.Equal(0, secondPassCount);
    }

    private async Task<(User Teacher, User Student)> SeedTeacherAndStudentAsync()
    {
        var teacher = await TestDataFactory.SeedUserAsync(_users, "Teacher One", "t@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var student = await TestDataFactory.SeedUserAsync(_users, "Student One", "s@quizzer.com", UserRole.Student, _clock.UtcNow);
        return (teacher, student);
    }

    private Task<Test> SeedTestWithQuestionsAsync(User teacher) =>
        SeedTestWithQuestionsAsync(teacher, TestDataFactory.CreateFutureSchedule(NowUtc), "C# Quiz");

    private async Task<Test> SeedTestWithQuestionsAsync(User teacher, TestSchedule schedule, string title)
    {
        var topic = new Topic("C#", _clock.UtcNow);
        var test = TestDataFactory.CreateScheduledTest(teacher.Id, title, _clock.UtcNow, schedule: schedule);

        test.AddQuestion(TestDataFactory.CreateManualQuestion(test.Id, topic.Id, "Q1?", 2m, "Right 1", "Wrong 1"), teacher, _clock.UtcNow);
        test.AddQuestion(TestDataFactory.CreateManualQuestion(test.Id, topic.Id, "Q2?", 3m, "Right 2", "Wrong 2"), teacher, _clock.UtcNow);

        await _tests.AddAsync(test);
        return test;
    }
}