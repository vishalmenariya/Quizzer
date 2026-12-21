using Microsoft.EntityFrameworkCore;
using Quizzer.Core.Entities;
using Quizzer.Core.Interfaces;

namespace Quizzer.Data.Repositories;

public sealed class AuditLogRepository : IAuditLogRepository
{
    private readonly AppDbContext _dbContext;

    public AuditLogRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(AuditLog log)
    {
        await _dbContext.AuditLogs.AddAsync(log);
        await _dbContext.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<AuditLog>> GetRecentAsync(int count)
    {
        return await _dbContext.AuditLogs
            .AsNoTracking()
            .Include(a => a.Actor)
            .OrderByDescending(a => a.TimestampUtc)
            .Take(count)
            .ToListAsync();
    }
}