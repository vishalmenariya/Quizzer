using Quizzer.Core.Common;
using Quizzer.Core.ValueObjects;

namespace Quizzer.Core.Entities;

public sealed class AuditLog
{
    public Guid Id { get; private set; }
    public Guid? ActorId { get; private set; }
    public string Action { get; private set; } = string.Empty;
    public string EntityType { get; private set; } = string.Empty;
    public Guid EntityId { get; private set; }
    public string Details { get; private set; } = string.Empty;
    public DateTime TimestampUtc { get; private set; }

    public User? Actor { get; private set; }

    private AuditLog()
    {
    }

    private AuditLog(Guid? actorId, AuditEvent auditEvent, DateTime timestampUtc)
    {
        ArgumentNullException.ThrowIfNull(auditEvent);

        Id = Guid.NewGuid();
        ActorId = actorId;
        Action = auditEvent.Action;
        EntityType = auditEvent.EntityType;
        EntityId = auditEvent.EntityId;
        Details = auditEvent.Details;
        TimestampUtc = timestampUtc;
    }

    public static AuditLog ForUser(Guid actorId, AuditEvent auditEvent, DateTime timestampUtc)
    {
        Guard.AgainstEmpty(actorId, "Actor ID", nameof(actorId));
        return new AuditLog(actorId, auditEvent, timestampUtc);
    }

    public static AuditLog ForSystem(AuditEvent auditEvent, DateTime timestampUtc)
    {
        return new AuditLog(actorId: null, auditEvent, timestampUtc);
    }
}