using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Services;

public sealed class AuthService : IAuthService
{
    private readonly IUserRepository _users;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAuditService _audit;
    private readonly IClock _clock;

    // Constructor uses 4 DI-injected dependencies (distinct types wired by the container, not manual call-site arguments).
    public AuthService(
        IUserRepository users,
        IPasswordHasher passwordHasher,
        IAuditService audit,
        IClock clock)
    {
        _users = users;
        _passwordHasher = passwordHasher;
        _audit = audit;
        _clock = clock;
    }

    public async Task<User> RegisterAsync(RegisterUserRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        EnsureSelfRegistrationRoleAllowed(request.Role);

        await EnsureEmailIsAvailableAsync(request.Email);

        var user = CreateUser(request);
        await _users.AddAsync(user);
        await RecordAuditAsync(user.Id, "USER_REGISTERED", $"Role: {user.Role}");

        return user;
    }

    public async Task<User> LoginAsync(LoginCredentials credentials)
    {
        ArgumentNullException.ThrowIfNull(credentials);

        var user = await _users.FindByEmailAsync(credentials.Email);

        EnsureValidCredentials(user, credentials.Password);
        EnsureAccountIsActive(user!);

        await RecordAuditAsync(user!.Id, "USER_LOGGED_IN", user.Email);
        return user;
    }

    public async Task ChangePasswordAsync(ChangePasswordRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await FindRequiredUserAsync(request.UserId);
        EnsureValidCredentials(user, request.CurrentPassword);

        var newHash = _passwordHasher.Hash(request.NewPassword);
        user.UpdatePasswordHash(newHash);

        await _users.UpdateAsync(user);
        await RecordAuditAsync(user.Id, "PASSWORD_CHANGED", user.Email);
    }

    public async Task UpdateProfileNameAsync(Guid userId, string newName)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));

        var user = await FindRequiredUserAsync(userId);
        user.UpdateName(newName);

        await _users.UpdateAsync(user);
        await RecordAuditAsync(user.Id, "PROFILE_UPDATED", $"New name: {user.Name}");
    }

    private async Task EnsureEmailIsAvailableAsync(string normalizedEmail)
    {
        if (await _users.ExistsByEmailAsync(normalizedEmail))
            throw new DuplicateEmailException(normalizedEmail);
    }

    private User CreateUser(RegisterUserRequest request)
    {
        var passwordHash = _passwordHasher.Hash(request.Password);
        var registration = new UserRegistration(request.Name, request.Email, passwordHash, request.Role);
        return new User(registration, _clock.UtcNow);
    }

    private void EnsureValidCredentials(User? user, string plainTextPassword)
    {
        if (user is null || !_passwordHasher.Verify(plainTextPassword, user.PasswordHash))
            throw new InvalidCredentialsException();
    }

    private static void EnsureAccountIsActive(User user)
    {
        if (!user.IsActive)
            throw new AccountDeactivatedException();
    }

    private static void EnsureSelfRegistrationRoleAllowed(UserRole role)
    {
        if (role != UserRole.Student)
            throw new SelfRegistrationRoleNotAllowedException(role);
    }

    private async Task<User> FindRequiredUserAsync(Guid userId)
    {
        var user = await _users.FindByIdAsync(userId);
        return user ?? throw new InvalidCredentialsException();
    }

    private Task RecordAuditAsync(Guid userId, string action, string details)
    {
        var auditEvent = new AuditEvent(action, nameof(User), userId, details);
        return _audit.RecordUserActionAsync(userId, auditEvent);
    }
}