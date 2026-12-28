namespace Quizzer.Core.ValueObjects;

public sealed record AuditLogEntryView(
    Guid Id,
    DateTime TimestampUtc,
    string ActorLabel,
    string Action,
    string EntityType,
    Guid EntityId,
    string Details);