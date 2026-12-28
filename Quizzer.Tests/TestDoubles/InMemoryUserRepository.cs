using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Interfaces;

namespace Quizzer.Tests.TestDoubles;

public sealed class InMemoryUserRepository : IUserRepository
{
    private readonly List<User> _users = new();

    public Task<User?> FindByIdAsync(Guid id) =>
        Task.FromResult(_users.FirstOrDefault(u => u.Id == id));

    public Task<User?> FindByEmailAsync(string normalizedEmail) =>
        Task.FromResult(_users.FirstOrDefault(u => u.Email == normalizedEmail));

    public Task<bool> ExistsByEmailAsync(string normalizedEmail) =>
        Task.FromResult(_users.Any(u => u.Email == normalizedEmail));

    public Task<IReadOnlyList<User>> GetAllAsync() =>
        Task.FromResult<IReadOnlyList<User>>(OrderedUsers().ToList());

    public Task<IReadOnlyList<User>> GetActiveAsync() =>
        Task.FromResult<IReadOnlyList<User>>(OrderedUsers().Where(u => u.IsActive).ToList());

    public Task<IReadOnlyList<User>> GetByRoleAsync(UserRole role) =>
        Task.FromResult<IReadOnlyList<User>>(OrderedUsers().Where(u => u.Role == role).ToList());

    public Task<int> CountActiveByRoleAsync(UserRole role) =>
        Task.FromResult(_users.Count(u => u.Role == role && u.IsActive));

    public Task AddAsync(User user)
    {
        _users.Add(user);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(User user) => Task.CompletedTask;

    private IEnumerable<User> OrderedUsers() =>
        _users.OrderBy(u => u.Name).ThenBy(u => u.Email);
}