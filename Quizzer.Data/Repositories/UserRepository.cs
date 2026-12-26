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

    public async Task<IReadOnlyList<User>> GetAllAsync()
    {
        return await _db.Users
            .AsNoTracking()
            .OrderBy(u => u.Name)
            .ThenBy(u => u.Email)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<User>> GetActiveAsync()
    {
        return await _db.Users
            .AsNoTracking()
            .Where(u => u.IsActive)
            .OrderBy(u => u.Name)
            .ThenBy(u => u.Email)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<User>> GetByRoleAsync(UserRole role)
    {
        return await _db.Users
            .AsNoTracking()
            .Where(u => u.Role == role)
            .OrderBy(u => u.Name)
            .ThenBy(u => u.Email)
            .ToListAsync();
    }

    public Task<int> CountActiveByRoleAsync(UserRole role)
    {
        return _db.Users.CountAsync(u => u.Role == role && u.IsActive);
    }

    public async Task AddAsync(User user)
    {
        await _db.Users.AddAsync(user);
        await _db.SaveChangesAsync();
    }

    public async Task UpdateAsync(User user)
    {
        if (_db.Entry(user).State == EntityState.Detached)
            _db.Users.Update(user);

        await _db.SaveChangesAsync();
    }
}