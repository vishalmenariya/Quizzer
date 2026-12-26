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
        var schedule = new TestSchedule(new TimeWindow(NowUtc.AddHours(1), NowUtc.AddHours(2)), 30, _clock.UtcNow);
        var test = new Test(new TestMetadata("Empty Test"), teacher.Id, schedule, _clock.UtcNow);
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
        var q1 = test.Questions.First(q => q.Points == 2m);
        var q2 = test.Questions.First(q => q.Points == 3m);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _service.StartOrResumeAttemptAsync(studentId: student.Id, testId: test.Id);
        await _service.SaveAnswerAsync(
            student.Id,
            new SaveAnswerRequest(session.Attempt.Id, q1.Id, q1.Options.First(o => o.IsCorrect).Id));
        await _service.SaveAnswerAsync(
            student.Id,
            new SaveAnswerRequest(session.Attempt.Id, q2.Id, q2.Options.First(o => !o.IsCorrect).Id));

        // Change q2 answer to correct before submitting.
        await _service.SaveAnswerAsync(
            student.Id,
            new SaveAnswerRequest(session.Attempt.Id, q2.Id, q2.Options.First(o => o.IsCorrect).Id));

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
        var q1 = test.Questions.ElementAt(0);
        var q2 = test.Questions.ElementAt(1);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _service.StartOrResumeAttemptAsync(studentId: student.Id, testId: test.Id);

        await Assert.ThrowsAsync<InvalidOptionException>(() =>
            _service.SaveAnswerAsync(
                student.Id,
                new SaveAnswerRequest(session.Attempt.Id, q1.Id, q2.Options.First().Id)));
    }

    [Fact]
    public async Task SaveAnswerAsync_AfterDeadline_AutoSubmitsWithoutLateAnswer()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var test = await SeedTestWithQuestionsAsync(teacher);
        var q1 = test.Questions.First(q => q.Points == 2m);
        var q2 = test.Questions.First(q => q.Points == 3m);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _service.StartOrResumeAttemptAsync(studentId: student.Id, testId: test.Id);
        await _service.SaveAnswerAsync(
            student.Id,
            new SaveAnswerRequest(session.Attempt.Id, q1.Id, q1.Options.First(o => o.IsCorrect).Id));

        // Advance past the 30-minute duration deadline.
        _clock.AdvanceBy(TimeSpan.FromMinutes(35));

        await Assert.ThrowsAsync<AttemptExpiredException>(() =>
            _service.SaveAnswerAsync(
                student.Id,
                new SaveAnswerRequest(session.Attempt.Id, q2.Id, q2.Options.First(o => o.IsCorrect).Id)));

        Assert.Equal(AttemptStatus.AutoSubmitted, session.Attempt.Status);
        Assert.Equal(2m, session.Attempt.Score);
        Assert.Equal(NowUtc.AddHours(1).AddMinutes(30), session.Attempt.SubmittedAtUtc);
    }

    [Fact]
    public async Task StartOrResumeAttemptAsync_CappedByWindowEnd_AutoSubmitsAtEndTime()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var test = await SeedTestWithQuestionsAsync(teacher);
        var q1 = test.Questions.First(q => q.Points == 2m);

        // Start 10 minutes before window end (EndTimeUtc = NowUtc + 2h).
        _clock.AdvanceBy(TimeSpan.FromMinutes(110));
        var session = await _service.StartOrResumeAttemptAsync(studentId: student.Id, testId: test.Id);
        Assert.Equal(NowUtc.AddHours(2), session.EffectiveDeadlineUtc);

        await _service.SaveAnswerAsync(
            student.Id,
            new SaveAnswerRequest(session.Attempt.Id, q1.Id, q1.Options.First(o => o.IsCorrect).Id));

        // Advance past window end even though DurationMinutes is 30.
        _clock.AdvanceBy(TimeSpan.FromMinutes(15));
        var resumed = await _service.StartOrResumeAttemptAsync(studentId: student.Id, testId: test.Id);

        Assert.Equal(AttemptStatus.AutoSubmitted, resumed.Attempt.Status);
        Assert.Equal(2m, resumed.Attempt.Score);
        Assert.Equal(NowUtc.AddHours(2), resumed.Attempt.SubmittedAtUtc);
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
        var student2 = new User(
            new UserRegistration("Student Two", "s2@quizzer.com", "HASH:Pass@1", UserRole.Student),
            _clock.UtcNow);
        await _users.AddAsync(student2);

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
            new TimeWindow(NowUtc.AddMinutes(10), NowUtc.AddMinutes(40)),
            durationMinutes: 15,
            title: "Completed Quiz");
        var liveTest = await SeedTestWithQuestionsAsync(
            teacher,
            new TimeWindow(NowUtc.AddHours(1), NowUtc.AddHours(2)),
            durationMinutes: 30,
            title: "Live Quiz");
        var scheduledTest = await SeedTestWithQuestionsAsync(
            teacher,
            new TimeWindow(NowUtc.AddHours(3), NowUtc.AddHours(4)),
            durationMinutes: 30,
            title: "Scheduled Quiz");

        _clock.AdvanceBy(TimeSpan.FromHours(1));
        var session = await _service.StartOrResumeAttemptAsync(studentId: student.Id, testId: liveTest.Id);
        _clock.AdvanceBy(TimeSpan.FromMinutes(35));

        var listings = await _service.GetAvailableTestsAsync(student.Id);

        Assert.DoesNotContain(listings, t => t.TestId == completedTest.Id);
        Assert.Equal(2, listings.Count);
        Assert.Equal(liveTest.Id, listings[0].TestId);
        Assert.Equal(AttemptStatus.AutoSubmitted, listings[0].AttemptStatus);
        Assert.Equal(AttemptStatus.AutoSubmitted, session.Attempt.Status);
        Assert.Equal(scheduledTest.Id, listings[1].TestId);
        Assert.Null(listings[1].AttemptStatus);
    }

    [Fact]
    public async Task GetStudentAttemptsAsync_ReturnsAutoSubmittedSummaryAfterDeadline()
    {
        var (teacher, student) = await SeedTeacherAndStudentAsync();
        var test = await SeedTestWithQuestionsAsync(teacher);
        var q1 = test.Questions.First(q => q.Points == 2m);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        var session = await _service.StartOrResumeAttemptAsync(studentId: student.Id, testId: test.Id);
        await _service.SaveAnswerAsync(
            student.Id,
            new SaveAnswerRequest(session.Attempt.Id, q1.Id, q1.Options.First(o => o.IsCorrect).Id));

        _clock.AdvanceBy(TimeSpan.FromMinutes(40));
        var summaries = await _service.GetStudentAttemptsAsync(student.Id);

        var summary = Assert.Single(summaries);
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
        var firstPass = await _service.AutoSubmitExpiredAttemptsAsync(student.Id);
        var secondPass = await _service.AutoSubmitExpiredAttemptsAsync(student.Id);

        Assert.Equal(1, firstPass);
        Assert.Equal(0, secondPass);
    }

    private async Task<(User Teacher, User Student)> SeedTeacherAndStudentAsync()
    {
        var teacher = new User(
            new UserRegistration("Teacher One", "t@quizzer.com", "HASH:Pass@1", UserRole.Teacher),
            _clock.UtcNow);
        var student = new User(
            new UserRegistration("Student One", "s@quizzer.com", "HASH:Pass@1", UserRole.Student),
            _clock.UtcNow);
        await _users.AddAsync(teacher);
        await _users.AddAsync(student);
        return (teacher, student);
    }

    private Task<Test> SeedTestWithQuestionsAsync(User teacher)
    {
        return SeedTestWithQuestionsAsync(
            teacher,
            new TimeWindow(NowUtc.AddHours(1), NowUtc.AddHours(2)),
            durationMinutes: 30,
            title: "C# Quiz");
    }

    private async Task<Test> SeedTestWithQuestionsAsync(
        User teacher,
        TimeWindow window,
        int durationMinutes,
        string title)
    {
        var topic = new Topic("C#", _clock.UtcNow);
        var schedule = new TestSchedule(window, durationMinutes, _clock.UtcNow);
        var test = new Test(new TestMetadata(title), teacher.Id, schedule, _clock.UtcNow);

        var q1 = Question.CreateManual(test.Id, new QuestionDetails(topic.Id, "Q1?", 2m));
        q1.AddOption(Option.CreateCorrect(q1.Id, "Right 1"));
        q1.AddOption(Option.CreateIncorrect(q1.Id, "Wrong 1"));

        var q2 = Question.CreateManual(test.Id, new QuestionDetails(topic.Id, "Q2?", 3m));
        q2.AddOption(Option.CreateCorrect(q2.Id, "Right 2"));
        q2.AddOption(Option.CreateIncorrect(q2.Id, "Wrong 2"));

        test.AddQuestion(q1, teacher, _clock.UtcNow);
        test.AddQuestion(q2, teacher, _clock.UtcNow);

        await _tests.AddAsync(test);
        return test;
    }

    [Fact]
    public async Task GetAvailableTestsAsync_DeactivatedStudent_ThrowsAccountDeactivatedException()
    {
        var (_, student) = await SeedTeacherAndStudentAsync();
        student.Deactivate();

        await Assert.ThrowsAsync<AccountDeactivatedException>(() =>
            _service.GetAvailableTestsAsync(student.Id));
    }
}