using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Services;

public sealed class AdminUserService : IAdminUserService
{
    private readonly IUserRepository _users;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAuditService _audit;
    private readonly IClock _clock;

    public AdminUserService(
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

    public async Task<IReadOnlyList<AdminUserView>> GetAllUsersAsync(Guid adminId)
    {
        await ServiceGuards.FindAuthorizedAdminAsync(_users, adminId, "list users");
        var users = await _users.GetAllAsync();
        return users.Select(MapToView).ToList();
    }

    public async Task<IReadOnlyList<AdminUserView>> GetActiveUsersAsync(Guid adminId)
    {
        await ServiceGuards.FindAuthorizedAdminAsync(_users, adminId, "list active users");
        var users = await _users.GetActiveAsync();
        return users.Select(MapToView).ToList();
    }

    public async Task<IReadOnlyList<AdminUserView>> GetUsersByRoleAsync(Guid adminId, UserRole role)
    {
        await ServiceGuards.FindAuthorizedAdminAsync(_users, adminId, "filter users by role");
        if (!Enum.IsDefined(role))
            throw new ArgumentOutOfRangeException(nameof(role), "Invalid user role.");

        var users = await _users.GetByRoleAsync(role);
        return users.Select(MapToView).ToList();
    }

    public async Task<AdminUserView> GetUserByEmailAsync(Guid adminId, string email)
    {
        await ServiceGuards.FindAuthorizedAdminAsync(_users, adminId, "look up users");
        var normalizedEmail = User.NormalizeEmail(email);
        var user = await _users.FindByEmailAsync(normalizedEmail)
            ?? throw new UserNotFoundException(normalizedEmail);

        return MapToView(user);
    }

    public async Task<AdminUserView> CreateUserAsync(Guid adminId, RegisterUserRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var admin = await ServiceGuards.FindAuthorizedAdminAsync(_users, adminId, "create users");
        if (await _users.ExistsByEmailAsync(request.Email))
            throw new DuplicateEmailException(request.Email);

        var passwordHash = _passwordHasher.Hash(request.Password);
        var registration = new UserRegistration(request.Name, request.Email, passwordHash, request.Role);
        var user = new User(registration, _clock.UtcNow);
        await _users.AddAsync(user);

        await _audit.RecordUserActionAsync(
            admin.Id,
            new AuditEvent(
                AuditActions.UserCreatedByAdmin,
                nameof(User),
                user.Id,
                $"Email: {user.Email}, Role: {user.Role}"));

        return MapToView(user);
    }

    public async Task<AdminUserView> ChangeUserRoleAsync(Guid adminId, Guid targetUserId, UserRole newRole)
    {
        var admin = await ServiceGuards.FindAuthorizedAdminAsync(_users, adminId, "change user roles");
        if (!Enum.IsDefined(newRole))
            throw new ArgumentOutOfRangeException(nameof(newRole), "Invalid user role.");

        var target = await FindRequiredUserAsync(targetUserId);
        if (target.Id == admin.Id)
            throw new SelfActionNotAllowedException("change the role of");

        if (target.Role == newRole)
            return MapToView(target);

        if (target.Role == UserRole.Admin && target.IsActive)
            await EnsureAnotherActiveAdminExistsAsync("demote");

        var previousRole = target.Role;
        target.ChangeRole(newRole);
        await _users.UpdateAsync(target);

        await _audit.RecordUserActionAsync(
            admin.Id,
            new AuditEvent(
                AuditActions.UserRoleChanged,
                nameof(User),
                target.Id,
                $"Email: {target.Email}, {previousRole} -> {newRole}"));

        return MapToView(target);
    }

    public async Task ActivateUserAsync(Guid adminId, Guid targetUserId)
    {
        var admin = await ServiceGuards.FindAuthorizedAdminAsync(_users, adminId, "activate users");
        var target = await FindRequiredUserAsync(targetUserId);

        if (target.IsActive)
            return;

        target.Activate();
        await _users.UpdateAsync(target);

        await _audit.RecordUserActionAsync(
            admin.Id,
            new AuditEvent(
                AuditActions.UserActivated,
                nameof(User),
                target.Id,
                $"Email: {target.Email}"));
    }

    public async Task DeactivateUserAsync(Guid adminId, Guid targetUserId)
    {
        var admin = await ServiceGuards.FindAuthorizedAdminAsync(_users, adminId, "deactivate users");
        var target = await FindRequiredUserAsync(targetUserId);

        if (target.Id == admin.Id)
            throw new SelfActionNotAllowedException("deactivate");

        if (!target.IsActive)
            return;

        if (target.Role == UserRole.Admin)
            await EnsureAnotherActiveAdminExistsAsync("deactivate");

        target.Deactivate();
        await _users.UpdateAsync(target);

        await _audit.RecordUserActionAsync(
            admin.Id,
            new AuditEvent(
                AuditActions.UserDeactivated,
                nameof(User),
                target.Id,
                $"Email: {target.Email}"));
    }

    private async Task EnsureAnotherActiveAdminExistsAsync(string action)
    {
        var activeAdmins = await _users.CountActiveByRoleAsync(UserRole.Admin);
        if (activeAdmins <= 1)
            throw new LastAdminProtectionException(action);
    }

    private async Task<User> FindRequiredUserAsync(Guid userId)
    {
        ServiceGuards.EnsureNotEmpty(userId, "Target user ID", nameof(userId));

        return await _users.FindByIdAsync(userId)
            ?? throw new UserNotFoundException(userId);
    }

    private static AdminUserView MapToView(User user)
    {
        return new AdminUserView(
            user.Id,
            user.Name,
            user.Email,
            user.Role,
            user.IsActive,
            user.CreatedAtUtc);
    }
}