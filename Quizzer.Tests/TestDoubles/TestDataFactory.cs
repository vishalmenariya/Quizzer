using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Tests.TestDoubles;

internal static class TestDataFactory
{
    public const string DefaultPasswordHash = "HASH:Pass@123";

    public static User CreateUser(string name, string email, UserRole role, DateTime createdAtUtc) =>
        new(new UserRegistration(name, email, DefaultPasswordHash, role), createdAtUtc);

    public static async Task<User> SeedUserAsync(
        IUserRepository users,
        string name,
        string email,
        UserRole role,
        DateTime createdAtUtc)
    {
        var user = CreateUser(name, email, role, createdAtUtc);
        await users.AddAsync(user);
        return user;
    }

    public static TestSchedule CreateFutureSchedule(
        DateTime nowUtc,
        double startInHours = 1,
        double windowHours = 1,
        int durationMinutes = 30)
    {
        var start = nowUtc.AddHours(startInHours);
        return new TestSchedule(new TimeWindow(start, start.AddHours(windowHours)), durationMinutes, nowUtc);
    }

    public static Test CreateScheduledTest(
        Guid teacherId,
        string title,
        DateTime nowUtc,
        string description = "",
        TestSchedule? schedule = null)
    {
        return new Test(
            new TestMetadata(title, description),
            teacherId,
            schedule ?? CreateFutureSchedule(nowUtc),
            nowUtc);
    }

    public static Question CreateManualQuestion(
        Guid testId,
        Guid topicId,
        string text,
        decimal points,
        string correctText,
        string incorrectText)
    {
        var question = Question.CreateManual(testId, new QuestionDetails(topicId, text, points));
        question.AddOption(Option.CreateCorrect(question.Id, correctText));
        question.AddOption(Option.CreateIncorrect(question.Id, incorrectText));
        return question;
    }
}