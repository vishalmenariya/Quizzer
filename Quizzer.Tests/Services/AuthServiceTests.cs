using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Services;
using Quizzer.Core.ValueObjects;
using Quizzer.Tests.TestDoubles;

namespace Quizzer.Tests.Services;

public sealed class AuthServiceTests
{
    private readonly InMemoryUserRepository _users = new();
    private readonly FakePasswordHasher _hasher = new();
    private readonly SpyAuditService _audit = new();
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc));
    private readonly AuthService _service;

    public AuthServiceTests()
    {
        _service = new AuthService(_users, _hasher, _audit, _clock);
    }

    [Fact]
    public async Task RegisterAsync_NewEmail_CreatesActiveUserWithNormalizedEmail()
    {
        var request = new RegisterUserRequest("Alice", "  ALICE@Quizzer.com ", "Pass@123", UserRole.Student);

        var user = await _service.RegisterAsync(request);

        Assert.Equal("alice@quizzer.com", user.Email);
        Assert.True(user.IsActive);
        Assert.Equal(AuditActions.UserRegistered, _audit.Recorded.Single().Event.Action);
    }

    [Fact]
    public async Task RegisterAsync_DuplicateEmail_ThrowsDuplicateEmailException()
    {
        await RegisterUserAsync("alice@quizzer.com", UserRole.Student);

        await Assert.ThrowsAsync<DuplicateEmailException>(() =>
            RegisterUserAsync("ALICE@quizzer.com", UserRole.Student));
    }

    [Theory]
    [InlineData(UserRole.Teacher)]
    [InlineData(UserRole.Admin)]
    public async Task RegisterAsync_NonStudentRole_ThrowsSelfRegistrationRoleNotAllowedException(UserRole role)
    {
        await Assert.ThrowsAsync<SelfRegistrationRoleNotAllowedException>(() =>
            RegisterUserAsync("staff@quizzer.com", role));
    }

    [Fact]
    public async Task LoginAsync_ValidCredentials_ReturnsUserAndRecordsAudit()
    {
        await RegisterUserAsync("alice@quizzer.com", UserRole.Student);

        var user = await _service.LoginAsync(new LoginCredentials("alice@quizzer.com", "Pass@123"));

        Assert.Equal("alice@quizzer.com", user.Email);
        Assert.Equal(AuditActions.UserLoggedIn, _audit.Recorded.Last().Event.Action);
    }

    [Fact]
    public async Task LoginAsync_WrongPassword_ThrowsInvalidCredentialsException()
    {
        await RegisterUserAsync("alice@quizzer.com", UserRole.Student);

        await Assert.ThrowsAsync<InvalidCredentialsException>(() =>
            _service.LoginAsync(new LoginCredentials("alice@quizzer.com", "WrongPass")));
    }

    [Fact]
    public async Task LoginAsync_UnknownEmail_ThrowsInvalidCredentialsException()
    {
        await Assert.ThrowsAsync<InvalidCredentialsException>(() =>
            _service.LoginAsync(new LoginCredentials("missing@quizzer.com", "Pass@123")));
    }

    [Fact]
    public async Task LoginAsync_DeactivatedAccount_ThrowsAccountDeactivatedException()
    {
        var user = await RegisterUserAsync("alice@quizzer.com", UserRole.Student);
        user.Deactivate();

        await Assert.ThrowsAsync<AccountDeactivatedException>(() =>
            _service.LoginAsync(new LoginCredentials("alice@quizzer.com", "Pass@123")));
    }

    [Fact]
    public async Task ChangePasswordAsync_ValidCurrentPassword_UpdatesHash()
    {
        var user = await RegisterUserAsync("alice@quizzer.com", UserRole.Student);
        var request = new ChangePasswordRequest("Pass@123", "NewPass@456");

        await _service.ChangePasswordAsync(user.Id, request);

        Assert.True(_hasher.Verify("NewPass@456", user.PasswordHash));
        Assert.Equal(AuditActions.PasswordChanged, _audit.Recorded.Last().Event.Action);
    }

    [Fact]
    public async Task ChangePasswordAsync_WrongCurrentPassword_ThrowsInvalidCredentialsException()
    {
        var user = await RegisterUserAsync("alice@quizzer.com", UserRole.Student);
        var request = new ChangePasswordRequest("WrongCurrent", "NewPass@456");

        await Assert.ThrowsAsync<InvalidCredentialsException>(() =>
            _service.ChangePasswordAsync(user.Id, request));
    }

    [Fact]
    public async Task ChangePasswordAsync_UnknownUser_ThrowsUserNotFoundException()
    {
        var request = new ChangePasswordRequest("Pass@123", "NewPass@456");

        await Assert.ThrowsAsync<UserNotFoundException>(() =>
            _service.ChangePasswordAsync(Guid.NewGuid(), request));
    }

    [Fact]
    public async Task ChangePasswordAsync_DeactivatedAccount_ThrowsAccountDeactivatedException()
    {
        var user = await RegisterUserAsync("alice@quizzer.com", UserRole.Student);
        user.Deactivate();

        await Assert.ThrowsAsync<AccountDeactivatedException>(() =>
            _service.ChangePasswordAsync(user.Id, new ChangePasswordRequest("Pass@123", "NewPass@456")));
    }

    [Fact]
    public async Task UpdateProfileNameAsync_ValidName_UpdatesUserName()
    {
        var user = await RegisterUserAsync("alice@quizzer.com", UserRole.Student);

        await _service.UpdateProfileNameAsync(user.Id, "  Alice Smith  ");

        Assert.Equal("Alice Smith", user.Name);
        Assert.Equal(AuditActions.ProfileUpdated, _audit.Recorded.Last().Event.Action);
    }

    [Fact]
    public async Task UpdateProfileNameAsync_DeactivatedAccount_ThrowsAccountDeactivatedException()
    {
        var user = await RegisterUserAsync("alice@quizzer.com", UserRole.Student);
        user.Deactivate();

        await Assert.ThrowsAsync<AccountDeactivatedException>(() =>
            _service.UpdateProfileNameAsync(user.Id, "Alice Smith"));
    }

    private Task<User> RegisterUserAsync(string email, UserRole role)
    {
        var request = new RegisterUserRequest("Alice", email, "Pass@123", role);
        return _service.RegisterAsync(request);
    }
}