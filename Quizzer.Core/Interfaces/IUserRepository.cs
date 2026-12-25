using Quizzer.Core.Entities;
using Quizzer.Core.Enums;

namespace Quizzer.Core.Interfaces;

public interface IUserRepository
{
    Task<User?> FindByIdAsync(Guid id);
    Task<User?> FindByEmailAsync(string normalizedEmail);
    Task<bool> ExistsByEmailAsync(string normalizedEmail);
    Task<IReadOnlyList<User>> GetAllAsync();
    Task<IReadOnlyList<User>> GetActiveAsync();
    Task<IReadOnlyList<User>> GetByRoleAsync(UserRole role);
    Task<int> CountActiveByRoleAsync(UserRole role);
    Task AddAsync(User user);
    Task UpdateAsync(User user);
}