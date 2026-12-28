using Microsoft.EntityFrameworkCore;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Interfaces;

namespace Quizzer.Data.Repositories;

public sealed class UserRepository : IUserRepository
{
    private readonly AppDbContext _db;

    public UserRepository(AppDbContext db)
    {
        _db = db;
    }

    public Task<User?> FindByIdAsync(Guid id)
    {
        return _db.Users.FirstOrDefaultAsync(u => u.Id == id);
    }

    public Task<User?> FindByEmailAsync(string normalizedEmail)
    {
        return _db.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail);
    }

    public Task<bool> ExistsByEmailAsync(string normalizedEmail)
    {
        return _db.Users.AnyAsync(u => u.Email == normalizedEmail);
    }

    public async Task<IReadOnlyList<User>> GetAllAsync() =>
        await OrderedReadOnlyUsers().ToListAsync();

    public async Task<IReadOnlyList<User>> GetActiveAsync() =>
        await OrderedReadOnlyUsers().Where(u => u.IsActive).ToListAsync();

    public async Task<IReadOnlyList<User>> GetByRoleAsync(UserRole role) =>
        await OrderedReadOnlyUsers().Where(u => u.Role == role).ToListAsync();

    public Task<int> CountActiveByRoleAsync(UserRole role)
    {
        return _db.Users.CountAsync(u => u.Role == role && u.IsActive);
    }

    public Task AddAsync(User user) => _db.SaveAddedAsync(user);

    public Task UpdateAsync(User user) => _db.SaveUpdatedAsync(user);

    private IQueryable<User> OrderedReadOnlyUsers() =>
        _db.Users
            .AsNoTracking()
            .OrderBy(u => u.Name)
            .ThenBy(u => u.Email);
}