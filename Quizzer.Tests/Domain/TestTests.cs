using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Core.ValueObjects;
using Quizzer.Tests.TestDoubles;

namespace Quizzer.Tests.Domain;

public sealed class TestTests
{
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc));

    [Fact]
    public void Reschedule_ByCreatorBeforeStart_UpdatesSchedule()
    {
        var teacher = CreateUser("Alice", "alice@quizzer.com", UserRole.Teacher);
        var test = CreateScheduledTest(teacher.Id);
        var newSchedule = CreateScheduleStartingIn(hoursFromNow: 4);

        test.Reschedule(newSchedule, teacher, _clock.UtcNow);

        Assert.Equal(newSchedule, test.Schedule);
    }

    [Fact]
    public void Reschedule_ByAdminBeforeStart_UpdatesSchedule()
    {
        var teacher = CreateUser("Alice", "alice@quizzer.com", UserRole.Teacher);
        var admin = CreateUser("Admin", "admin@quizzer.com", UserRole.Admin);
        var test = CreateScheduledTest(teacher.Id);
        var newSchedule = CreateScheduleStartingIn(hoursFromNow: 4);

        test.Reschedule(newSchedule, admin, _clock.UtcNow);

        Assert.Equal(newSchedule, test.Schedule);
    }

    [Fact]
    public void Reschedule_ByDifferentTeacher_ThrowsUnauthorizedTestAccessException()
    {
        var creator = CreateUser("Alice", "alice@quizzer.com", UserRole.Teacher);
        var otherTeacher = CreateUser("Bob", "bob@quizzer.com", UserRole.Teacher);
        var test = CreateScheduledTest(creator.Id);
        var newSchedule = CreateScheduleStartingIn(hoursFromNow: 4);

        Assert.Throws<UnauthorizedTestAccessException>(() =>
            test.Reschedule(newSchedule, otherTeacher, _clock.UtcNow));
    }

    [Fact]
    public void Reschedule_AfterTestStarted_ThrowsTestAlreadyStartedException()
    {
        var teacher = CreateUser("Alice", "alice@quizzer.com", UserRole.Teacher);
        var test = CreateScheduledTest(teacher.Id);
        _clock.AdvanceBy(TimeSpan.FromHours(1));
        var newSchedule = CreateScheduleStartingIn(hoursFromNow: 4);

        Assert.Throws<TestAlreadyStartedException>(() =>
            test.Reschedule(newSchedule, teacher, _clock.UtcNow));
    }

    [Fact]
    public void AddQuestion_AfterTestStarted_ThrowsTestAlreadyStartedException()
    {
        var teacher = CreateUser("Alice", "alice@quizzer.com", UserRole.Teacher);
        var test = CreateScheduledTest(teacher.Id);
        var details = new QuestionDetails(Guid.NewGuid(), "What is 3NF?", points: 2m);
        var question = Question.CreateManual(test.Id, details);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        Assert.Throws<TestAlreadyStartedException>(() =>
            test.AddQuestion(question, teacher, _clock.UtcNow));
    }

    private User CreateUser(string name, string email, UserRole role)
    {
        var registration = new UserRegistration(name, email, "hashed-password", role);
        return new User(registration, _clock.UtcNow);
    }

    private Test CreateScheduledTest(Guid teacherId)
    {
        var metadata = new TestMetadata("SQL Fundamentals", "Normalization and Joins");
        var schedule = CreateScheduleStartingIn(hoursFromNow: 1);
        return new Test(metadata, teacherId, schedule, _clock.UtcNow);
    }

    private TestSchedule CreateScheduleStartingIn(int hoursFromNow)
    {
        var start = _clock.UtcNow.AddHours(hoursFromNow);
        var window = new TimeWindow(start, start.AddHours(1));
        return new TestSchedule(window, durationMinutes: 30, _clock.UtcNow);
    }
}