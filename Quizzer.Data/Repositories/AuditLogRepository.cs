using Microsoft.EntityFrameworkCore;
using Quizzer.Core.Entities;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Data.Repositories;

public sealed class AuditLogRepository : IAuditLogRepository
{
    private readonly AppDbContext _db;

    public AuditLogRepository(AppDbContext db)
    {
        _db = db;
    }

    public Task AddAsync(AuditLog log) => _db.SaveAddedAsync(log);

    public async Task<IReadOnlyList<AuditLog>> GetRecentAsync(int count)
    {
        return await ReadOnlyLogsWithActor()
            .OrderByDescending(a => a.TimestampUtc)
            .Take(count)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<AuditLog>> QueryAsync(AuditLogFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        filter.EnsureValid();

        var query = ReadOnlyLogsWithActor();

        if (filter.ActorId.HasValue)
            query = query.Where(a => a.ActorId == filter.ActorId.Value);

        if (!string.IsNullOrWhiteSpace(filter.Action))
        {
            var normalizedAction = filter.Action.Trim().ToUpperInvariant();
            query = query.Where(a => a.Action == normalizedAction);
        }

        if (!string.IsNullOrWhiteSpace(filter.EntityType))
        {
            var entityType = filter.EntityType.Trim();
            query = query.Where(a => a.EntityType == entityType);
        }

        if (filter.FromUtc.HasValue)
            query = query.Where(a => a.TimestampUtc >= filter.FromUtc.Value);

        if (filter.ToUtc.HasValue)
            query = query.Where(a => a.TimestampUtc <= filter.ToUtc.Value);

        return await query
            .OrderByDescending(a => a.TimestampUtc)
            .Take(filter.Limit)
            .ToListAsync();
    }

    private IQueryable<AuditLog> ReadOnlyLogsWithActor() =>
        _db.AuditLogs
            .AsNoTracking()
            .Include(a => a.Actor);
}