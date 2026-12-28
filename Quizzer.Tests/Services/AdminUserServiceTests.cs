using Quizzer.Core.Common;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Services;
using Quizzer.Core.ValueObjects;
using Quizzer.Tests.TestDoubles;

namespace Quizzer.Tests.Services;

public sealed class AdminUserServiceTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 25, 8, 0, 0, DateTimeKind.Utc);

    private readonly InMemoryUserRepository _users = new();
    private readonly FakePasswordHasher _hasher = new();
    private readonly SpyAuditService _audit = new();
    private readonly FakeClock _clock = new(NowUtc);
    private readonly AdminUserService _service;

    public AdminUserServiceTests()
    {
        _service = new AdminUserService(_users, _hasher, _audit, _clock);
    }

    [Fact]
    public async Task CreateUserAsync_TeacherRole_CreatesAndAuditsWithoutExposingPasswordHash()
    {
        var admin = await TestDataFactory.SeedUserAsync(_users, "Admin", "admin@quizzer.com", UserRole.Admin, _clock.UtcNow);

        var created = await _service.CreateUserAsync(
            admin.Id,
            new RegisterUserRequest("New Teacher", "t1@quizzer.com", "Strong@123", UserRole.Teacher));

        var saved = await _users.FindByIdAsync(created.Id);
        Assert.NotNull(saved);
        Assert.NotEqual("Strong@123", saved.PasswordHash);
        Assert.Equal(UserRole.Teacher, created.Role);
        Assert.True(created.IsActive);
        Assert.Equal(AuditActions.UserCreatedByAdmin, _audit.Recorded.Single().Event.Action);
    }

    [Fact]
    public async Task CreateUserAsync_DuplicateEmail_ThrowsDuplicateEmailException()
    {
        var admin = await TestDataFactory.SeedUserAsync(_users, "Admin", "admin@quizzer.com", UserRole.Admin, _clock.UtcNow);
        await TestDataFactory.SeedUserAsync(_users, "Existing", "existing@quizzer.com", UserRole.Student, _clock.UtcNow);

        await Assert.ThrowsAsync<DuplicateEmailException>(() =>
            _service.CreateUserAsync(
                admin.Id,
                new RegisterUserRequest("Dup User", "EXISTING@quizzer.com", "Strong@123", UserRole.Teacher)));
    }

    [Fact]
    public async Task CreateUserAsync_ByTeacher_ThrowsUnauthorizedRoleException()
    {
        var teacher = await TestDataFactory.SeedUserAsync(_users, "Teacher", "teacher@quizzer.com", UserRole.Teacher, _clock.UtcNow);

        await Assert.ThrowsAsync<UnauthorizedRoleException>(() =>
            _service.CreateUserAsync(
                teacher.Id,
                new RegisterUserRequest("Student", "s@quizzer.com", "Strong@123", UserRole.Student)));
    }

    [Fact]
    public async Task ChangeUserRoleAsync_PromoteStudentToTeacher_UpdatesAndAudits()
    {
        var admin = await TestDataFactory.SeedUserAsync(_users, "Admin", "admin@quizzer.com", UserRole.Admin, _clock.UtcNow);
        var student = await TestDataFactory.SeedUserAsync(_users, "Student", "s@quizzer.com", UserRole.Student, _clock.UtcNow);

        var updated = await _service.ChangeUserRoleAsync(admin.Id, student.Id, UserRole.Teacher);

        Assert.Equal(UserRole.Teacher, updated.Role);
        Assert.Equal(AuditActions.UserRoleChanged, _audit.Recorded.Single().Event.Action);
    }

    [Fact]
    public async Task ChangeUserRoleAsync_SameRole_IsIdempotentAndDoesNotAudit()
    {
        var admin = await TestDataFactory.SeedUserAsync(_users, "Admin", "admin@quizzer.com", UserRole.Admin, _clock.UtcNow);
        var student = await TestDataFactory.SeedUserAsync(_users, "Student", "s@quizzer.com", UserRole.Student, _clock.UtcNow);

        await _service.ChangeUserRoleAsync(admin.Id, student.Id, UserRole.Student);

        Assert.Empty(_audit.Recorded);
    }

    [Fact]
    public async Task ChangeUserRoleAsync_SelfDemotion_ThrowsSelfActionNotAllowedException()
    {
        var admin = await TestDataFactory.SeedUserAsync(_users, "Admin", "admin@quizzer.com", UserRole.Admin, _clock.UtcNow);

        await Assert.ThrowsAsync<SelfActionNotAllowedException>(() =>
            _service.ChangeUserRoleAsync(admin.Id, admin.Id, UserRole.Teacher));
    }

    [Fact]
    public async Task DeactivateUserAsync_SelfDeactivation_ThrowsSelfActionNotAllowedException()
    {
        var admin = await TestDataFactory.SeedUserAsync(_users, "Admin", "admin@quizzer.com", UserRole.Admin, _clock.UtcNow);

        await Assert.ThrowsAsync<SelfActionNotAllowedException>(() =>
            _service.DeactivateUserAsync(admin.Id, admin.Id));
    }

    [Fact]
    public async Task DeactivateUserAsync_AnotherActiveAdminExists_Succeeds()
    {
        var admin1 = await TestDataFactory.SeedUserAsync(_users, "Admin One", "a1@quizzer.com", UserRole.Admin, _clock.UtcNow);
        var admin2 = await TestDataFactory.SeedUserAsync(_users, "Admin Two", "a2@quizzer.com", UserRole.Admin, _clock.UtcNow);

        await _service.DeactivateUserAsync(admin1.Id, admin2.Id);

        Assert.False(admin2.IsActive);
        Assert.Equal(AuditActions.UserDeactivated, _audit.Recorded.Single().Event.Action);
    }

    [Fact]
    public async Task DeactivateUserAsync_AlreadyInactive_IsIdempotent()
    {
        var admin = await TestDataFactory.SeedUserAsync(_users, "Admin", "admin@quizzer.com", UserRole.Admin, _clock.UtcNow);
        var student = await TestDataFactory.SeedUserAsync(_users, "Student", "s@quizzer.com", UserRole.Student, _clock.UtcNow);
        await _service.DeactivateUserAsync(admin.Id, student.Id);

        await _service.DeactivateUserAsync(admin.Id, student.Id);

        Assert.Single(_audit.Recorded);
    }

    [Fact]
    public async Task ActivateUserAsync_DeactivatedUser_ReactivatesAndAudits()
    {
        var admin = await TestDataFactory.SeedUserAsync(_users, "Admin", "admin@quizzer.com", UserRole.Admin, _clock.UtcNow);
        var student = await TestDataFactory.SeedUserAsync(_users, "Student", "s@quizzer.com", UserRole.Student, _clock.UtcNow);
        student.Deactivate();

        await _service.ActivateUserAsync(admin.Id, student.Id);

        Assert.True(student.IsActive);
        Assert.Equal(AuditActions.UserActivated, _audit.Recorded.Single().Event.Action);
    }

    [Fact]
    public async Task GetActiveUsersAsync_ExcludesDeactivatedUsers()
    {
        var admin = await TestDataFactory.SeedUserAsync(_users, "Admin", "admin@quizzer.com", UserRole.Admin, _clock.UtcNow);
        var activeStudent = await TestDataFactory.SeedUserAsync(_users, "Active", "active@quizzer.com", UserRole.Student, _clock.UtcNow);
        var inactiveStudent = await TestDataFactory.SeedUserAsync(_users, "Inactive", "inactive@quizzer.com", UserRole.Student, _clock.UtcNow);
        inactiveStudent.Deactivate();

        var active = await _service.GetActiveUsersAsync(admin.Id);

        Assert.Equal(2, active.Count);
        Assert.Contains(active, u => u.Id == activeStudent.Id);
        Assert.DoesNotContain(active, u => u.Id == inactiveStudent.Id);
    }

    [Fact]
    public async Task GetAllUsersAsync_DeactivatedAdmin_ThrowsAccountDeactivatedException()
    {
        var admin = await TestDataFactory.SeedUserAsync(_users, "Admin", "admin@quizzer.com", UserRole.Admin, _clock.UtcNow);
        admin.Deactivate();

        await Assert.ThrowsAsync<AccountDeactivatedException>(() =>
            _service.GetAllUsersAsync(admin.Id));
    }

    [Fact]
    public async Task GetUsersByRoleAsync_FiltersStrictlyByRole()
    {
        var admin = await TestDataFactory.SeedUserAsync(_users, "Admin", "admin@quizzer.com", UserRole.Admin, _clock.UtcNow);
        await TestDataFactory.SeedUserAsync(_users, "Teacher One", "t1@quizzer.com", UserRole.Teacher, _clock.UtcNow);
        await TestDataFactory.SeedUserAsync(_users, "Student One", "s1@quizzer.com", UserRole.Student, _clock.UtcNow);

        var teachers = await _service.GetUsersByRoleAsync(admin.Id, UserRole.Teacher);

        var single = Assert.Single(teachers);
        Assert.Equal("t1@quizzer.com", single.Email);
    }

    [Fact]
    public async Task GetUserByEmailAsync_UnknownEmail_ThrowsUserNotFoundExceptionWithEmail()
    {
        var admin = await TestDataFactory.SeedUserAsync(_users, "Admin", "admin@quizzer.com", UserRole.Admin, _clock.UtcNow);

        var ex = await Assert.ThrowsAsync<UserNotFoundException>(() =>
            _service.GetUserByEmailAsync(admin.Id, "missing@quizzer.com"));

        Assert.Contains("missing@quizzer.com", ex.Message);
    }
}