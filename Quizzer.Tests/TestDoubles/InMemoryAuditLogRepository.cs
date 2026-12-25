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
        return HydrateAndTakeAsync(_logs.OrderByDescending(l => l.TimestampUtc).Take(count));
    }

    public Task<IReadOnlyList<AuditLog>> QueryAsync(AuditLogFilter filter)
    {
        filter.EnsureValid();

        IEnumerable<AuditLog> query = _logs;

        if (filter.ActorId.HasValue)
            query = query.Where(l => l.ActorId == filter.ActorId.Value);

        if (!string.IsNullOrWhiteSpace(filter.Action))
            query = query.Where(l => string.Equals(l.Action, filter.Action.Trim(), StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(filter.EntityType))
            query = query.Where(l => string.Equals(l.EntityType, filter.EntityType.Trim(), StringComparison.OrdinalIgnoreCase));

        if (filter.FromUtc.HasValue)
            query = query.Where(l => l.TimestampUtc >= filter.FromUtc.Value);

        if (filter.ToUtc.HasValue)
            query = query.Where(l => l.TimestampUtc <= filter.ToUtc.Value);

        return HydrateAndTakeAsync(query.OrderByDescending(l => l.TimestampUtc).Take(filter.Limit));
    }

    private async Task<IReadOnlyList<AuditLog>> HydrateAndTakeAsync(IEnumerable<AuditLog> logs)
    {
        var list = logs.ToList();
        var actorProperty = typeof(AuditLog).GetProperty(nameof(AuditLog.Actor))!;

        foreach (var log in list.Where(l => l.ActorId.HasValue))
        {
            var actor = await _users.FindByIdAsync(log.ActorId!.Value);
            if (actor is not null)
                actorProperty.SetValue(log, actor);
        }

        return list;
    }
}