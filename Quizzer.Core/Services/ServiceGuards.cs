using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Interfaces;

namespace Quizzer.Core.Services;

internal static class ServiceGuards
{
    public static async Task<User> FindActiveUserAsync(
        IUserRepository users,
        Guid userId,
        string idLabel = "User ID",
        string paramName = "userId")
    {
        Guard.AgainstEmpty(userId, idLabel, paramName);

        var user = await users.FindByIdAsync(userId)
            ?? throw new UserNotFoundException(userId);

        if (!user.IsActive)
            throw new AccountDeactivatedException();

        return user;
    }

    public static async Task<User> FindAuthorizedAdminAsync(
        IUserRepository users,
        Guid adminId,
        string action)
    {
        var user = await FindActiveUserAsync(users, adminId, "Admin ID", nameof(adminId));
        if (user.Role != UserRole.Admin)
            throw new UnauthorizedRoleException(user.Role, action);

        return user;
    }

    public static async Task<User> FindAuthorizedStaffAsync(
        IUserRepository users,
        Guid actorId,
        string action)
    {
        var user = await FindActiveUserAsync(users, actorId, "Actor ID", nameof(actorId));
        if (user.Role is not (UserRole.Teacher or UserRole.Admin))
            throw new UnauthorizedRoleException(user.Role, action);

        return user;
    }

    public static async Task<User> FindAuthorizedStudentAsync(
        IUserRepository users,
        Guid studentId,
        string action)
    {
        var user = await FindActiveUserAsync(users, studentId, "Student ID", nameof(studentId));
        if (user.Role != UserRole.Student)
            throw new UnauthorizedRoleException(user.Role, action);

        return user;
    }

    public static async Task<Test> FindRequiredTestAsync(ITestRepository tests, Guid testId)
    {
        Guard.AgainstEmpty(testId, "Test ID", nameof(testId));

        return await tests.FindByIdAsync(testId)
            ?? throw new TestNotFoundException(testId);
    }

    public static async Task<Test> FindRequiredTestWithDetailsAsync(ITestRepository tests, Guid testId)
    {
        Guard.AgainstEmpty(testId, "Test ID", nameof(testId));

        return await tests.FindByIdWithDetailsAsync(testId)
            ?? throw new TestNotFoundException(testId);
    }

    public static async Task<Topic> FindRequiredTopicAsync(ITopicRepository topics, Guid topicId)
    {
        Guard.AgainstEmpty(topicId, "Topic ID", nameof(topicId));

        return await topics.FindByIdAsync(topicId)
            ?? throw new TopicNotFoundException(topicId);
    }
}