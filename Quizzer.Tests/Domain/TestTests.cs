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
        var teacher = TestDataFactory.CreateUser("Alice", "alice@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var test = TestDataFactory.CreateScheduledTest(teacher.Id, "SQL Fundamentals", _clock.UtcNow, "Normalization and Joins");
        var newSchedule = TestDataFactory.CreateFutureSchedule(_clock.UtcNow, startInHours: 4);

        test.Reschedule(newSchedule, teacher, _clock.UtcNow);

        Assert.Equal(newSchedule, test.Schedule);
    }

    [Fact]
    public void Reschedule_ByAdminBeforeStart_UpdatesSchedule()
    {
        var teacher = TestDataFactory.CreateUser("Alice", "alice@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var admin = TestDataFactory.CreateUser("Admin", "admin@quizzer.com", UserRole.Admin, _clock.UtcNow);
        var test = TestDataFactory.CreateScheduledTest(teacher.Id, "SQL Fundamentals", _clock.UtcNow, "Normalization and Joins");
        var newSchedule = TestDataFactory.CreateFutureSchedule(_clock.UtcNow, startInHours: 4);

        test.Reschedule(newSchedule, admin, _clock.UtcNow);

        Assert.Equal(newSchedule, test.Schedule);
    }

    [Fact]
    public void Reschedule_ByDifferentTeacher_ThrowsUnauthorizedTestAccessException()
    {
        var creator = TestDataFactory.CreateUser("Alice", "alice@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var otherTeacher = TestDataFactory.CreateUser("Bob", "bob@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var test = TestDataFactory.CreateScheduledTest(creator.Id, "SQL Fundamentals", _clock.UtcNow, "Normalization and Joins");
        var newSchedule = TestDataFactory.CreateFutureSchedule(_clock.UtcNow, startInHours: 4);

        Assert.Throws<UnauthorizedTestAccessException>(() =>
            test.Reschedule(newSchedule, otherTeacher, _clock.UtcNow));
    }

    [Fact]
    public void Reschedule_AfterTestStarted_ThrowsTestAlreadyStartedException()
    {
        var teacher = TestDataFactory.CreateUser("Alice", "alice@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var test = TestDataFactory.CreateScheduledTest(teacher.Id, "SQL Fundamentals", _clock.UtcNow, "Normalization and Joins");
        _clock.AdvanceBy(TimeSpan.FromHours(1));
        var newSchedule = TestDataFactory.CreateFutureSchedule(_clock.UtcNow, startInHours: 4);

        Assert.Throws<TestAlreadyStartedException>(() =>
            test.Reschedule(newSchedule, teacher, _clock.UtcNow));
    }

    [Fact]
    public void AddQuestion_AfterTestStarted_ThrowsTestAlreadyStartedException()
    {
        var teacher = TestDataFactory.CreateUser("Alice", "alice@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        var test = TestDataFactory.CreateScheduledTest(teacher.Id, "SQL Fundamentals", _clock.UtcNow, "Normalization and Joins");
        var details = new QuestionDetails(Guid.NewGuid(), "What is 3NF?", points: 2m);
        var question = Question.CreateManual(test.Id, details);
        _clock.AdvanceBy(TimeSpan.FromHours(1));

        Assert.Throws<TestAlreadyStartedException>(() =>
            test.AddQuestion(question, teacher, _clock.UtcNow));
    }
}