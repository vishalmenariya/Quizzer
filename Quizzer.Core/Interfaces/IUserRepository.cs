using Quizzer.Core.Entities;

namespace Quizzer.Core.Interfaces;

public interface IUserRepository
{
    Task<User?> FindByIdAsync(Guid id);
    Task<User?> FindByEmailAsync(string normalizedEmail);
    Task<bool> ExistsByEmailAsync(string normalizedEmail);
    Task AddAsync(User user);
    Task UpdateAsync(User user);
}