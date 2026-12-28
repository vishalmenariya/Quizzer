using Quizzer.Core.Enums;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Interfaces;

public interface IAdminUserService
{
    Task<IReadOnlyList<AdminUserView>> GetAllUsersAsync(Guid adminId);
    Task<IReadOnlyList<AdminUserView>> GetActiveUsersAsync(Guid adminId);
    Task<IReadOnlyList<AdminUserView>> GetUsersByRoleAsync(Guid adminId, UserRole role);
    Task<AdminUserView> GetUserByEmailAsync(Guid adminId, string email);
    Task<AdminUserView> CreateUserAsync(Guid adminId, RegisterUserRequest request);
    Task<AdminUserView> ChangeUserRoleAsync(Guid adminId, Guid targetUserId, UserRole newRole);
    Task ActivateUserAsync(Guid adminId, Guid targetUserId);
    Task DeactivateUserAsync(Guid adminId, Guid targetUserId);
}