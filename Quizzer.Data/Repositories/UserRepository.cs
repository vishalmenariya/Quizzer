using Microsoft.EntityFrameworkCore;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Interfaces;

namespace Quizzer.Data.Repositories;

public sealed class UserRepository : IUserRepository
{
    private readonly AppDbContext _dbContext;

    public UserRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<User?> FindByIdAsync(Guid id)
    {
        return _dbContext.Users.FirstOrDefaultAsync(u => u.Id == id);
    }

    public Task<User?> FindByEmailAsync(string normalizedEmail)
    {
        return _dbContext.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail);
    }

    public Task<bool> ExistsByEmailAsync(string normalizedEmail)
    {
        return _dbContext.Users.AnyAsync(u => u.Email == normalizedEmail);
    }

    public async Task<IReadOnlyList<User>> GetAllAsync()
    {
        return await _dbContext.Users
            .AsNoTracking()
            .OrderBy(u => u.Name)
            .ThenBy(u => u.Email)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<User>> GetActiveAsync()
    {
        return await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.IsActive)
            .OrderBy(u => u.Name)
            .ThenBy(u => u.Email)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<User>> GetByRoleAsync(UserRole role)
    {
        return await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Role == role)
            .OrderBy(u => u.Name)
            .ThenBy(u => u.Email)
            .ToListAsync();
    }

    public Task<int> CountActiveByRoleAsync(UserRole role)
    {
        return _dbContext.Users.CountAsync(u => u.Role == role && u.IsActive);
    }

    public async Task AddAsync(User user)
    {
        await _dbContext.Users.AddAsync(user);
        await _dbContext.SaveChangesAsync();
    }

    public async Task UpdateAsync(User user)
    {
        if (_dbContext.Entry(user).State == EntityState.Detached)
            _dbContext.Users.Update(user);

        await _dbContext.SaveChangesAsync();
    }
}