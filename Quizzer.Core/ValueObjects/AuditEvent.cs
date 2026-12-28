using Quizzer.Core.Common;

namespace Quizzer.Core.ValueObjects;

public sealed record AuditEvent
{
    public const int MaxActionLength = 50;
    public const int MaxEntityTypeLength = 50;
    public const int MaxDetailsLength = 1000;

    public string Action { get; }
    public string EntityType { get; }
    public Guid EntityId { get; }
    public string Details { get; }

    public AuditEvent(string action, string entityType, Guid entityId, string details = "")
    {
        Action = InputValidator.ValidateRequiredText(action, MaxActionLength, nameof(action));
        EntityType = InputValidator.ValidateRequiredText(entityType, MaxEntityTypeLength, nameof(entityType));
        EntityId = entityId;
        Details = InputValidator.ValidateOptionalText(details, MaxDetailsLength, "Details", nameof(details));
    }
}