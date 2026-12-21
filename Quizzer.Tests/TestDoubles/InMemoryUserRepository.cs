using Quizzer.Core.Entities;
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

    public Task AddAsync(User user)
    {
        _users.Add(user);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(User user) => Task.CompletedTask;
}