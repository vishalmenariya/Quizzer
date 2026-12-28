using Quizzer.Core.Entities;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Tests.TestDoubles;

public sealed class InMemoryAuditLogRepository : IAuditLogRepository
{
    private readonly List<AuditLog> _logs = new();
    private readonly InMemoryUserRepository _users;

    public InMemoryAuditLogRepository(InMemoryUserRepository users)
    {
        _users = users;
    }

    public Task AddAsync(AuditLog log)
    {
        _logs.Add(log);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<AuditLog>> GetRecentAsync(int count)
    {
        return HydrateAndTakeAsync(_logs.OrderByDescending(log => log.TimestampUtc).Take(count));
    }

    public Task<IReadOnlyList<AuditLog>> QueryAsync(AuditLogFilter filter)
    {
        filter.EnsureValid();

        IEnumerable<AuditLog> query = _logs;

        if (filter.ActorId.HasValue)
            query = query.Where(log => log.ActorId == filter.ActorId.Value);

        if (!string.IsNullOrWhiteSpace(filter.Action))
            query = query.Where(log => string.Equals(log.Action, filter.Action.Trim(), StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(filter.EntityType))
            query = query.Where(log => string.Equals(log.EntityType, filter.EntityType.Trim(), StringComparison.OrdinalIgnoreCase));

        if (filter.FromUtc.HasValue)
            query = query.Where(log => log.TimestampUtc >= filter.FromUtc.Value);

        if (filter.ToUtc.HasValue)
            query = query.Where(log => log.TimestampUtc <= filter.ToUtc.Value);

        return HydrateAndTakeAsync(query.OrderByDescending(log => log.TimestampUtc).Take(filter.Limit));
    }

    private async Task<IReadOnlyList<AuditLog>> HydrateAndTakeAsync(IEnumerable<AuditLog> logs)
    {
        var hydratedLogs = logs.ToList();
        await NavigationHydrator.SetAsync(
            hydratedLogs,
            nameof(AuditLog.Actor),
            log => log.ActorId,
            id => _users.FindByIdAsync(id));

        return hydratedLogs;
    }
}