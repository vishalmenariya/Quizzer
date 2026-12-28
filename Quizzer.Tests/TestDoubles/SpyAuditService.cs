using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Tests.TestDoubles;

public sealed class SpyAuditService : IAuditService
{
    private readonly List<(Guid? ActorId, AuditEvent Event)> _recorded = new();

    public IReadOnlyList<(Guid? ActorId, AuditEvent Event)> Recorded => _recorded.AsReadOnly();

    public Task RecordUserActionAsync(Guid actorId, AuditEvent auditEvent)
    {
        _recorded.Add((actorId, auditEvent));
        return Task.CompletedTask;
    }

    public Task RecordSystemActionAsync(AuditEvent auditEvent)
    {
        _recorded.Add((null, auditEvent));
        return Task.CompletedTask;
    }
}