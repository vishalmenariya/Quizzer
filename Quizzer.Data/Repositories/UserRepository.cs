using Microsoft.EntityFrameworkCore;
using Quizzer.Core.Entities;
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

    public async Task AddAsync(User user)
    {
        await _dbContext.Users.AddAsync(user);
        await _dbContext.SaveChangesAsync();
    }

    public async Task UpdateAsync(User user)
    {
        _dbContext.Users.Update(user);
        await _dbContext.SaveChangesAsync();
    }
}