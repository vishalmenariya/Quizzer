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

    private AuditLog(
        Guid? actorId,
        string action,
        string entityType,
        Guid entityId,
        string details,
        DateTime timestampUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(entityType);

        Id = Guid.NewGuid();
        ActorId = actorId;
        Action = action.Trim();
        EntityType = entityType.Trim();
        EntityId = entityId;
        Details = (details ?? string.Empty).Trim();
        TimestampUtc = timestampUtc;
    }

    public static AuditLog ForUser(
        Guid actorId,
        string action,
        string entityType,
        Guid entityId,
        string details,
        DateTime timestampUtc)
    {
        return new AuditLog(actorId, action, entityType, entityId, details, timestampUtc);
    }

    public static AuditLog ForSystem(
        string action,
        string entityType,
        Guid entityId,
        string details,
        DateTime timestampUtc)
    {
        return new AuditLog(actorId: null, action, entityType, entityId, details, timestampUtc);
    }
}