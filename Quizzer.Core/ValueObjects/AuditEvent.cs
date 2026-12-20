namespace Quizzer.Core.ValueObjects;

public sealed record AuditEvent
{
    public string Action { get; }
    public string EntityType { get; }
    public Guid EntityId { get; }
    public string Details { get; }

    public AuditEvent(string action, string entityType, Guid entityId, string details = "")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(entityType);

        Action = action.Trim();
        EntityType = entityType.Trim();
        EntityId = entityId;
        Details = (details ?? string.Empty).Trim();
    }
}