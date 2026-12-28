using Quizzer.Core.Common;

namespace Quizzer.Core.ValueObjects;

public sealed record AuditLogFilter
{
    public const int DefaultLimit = 50;
    public const int MaxLimit = 200;

    public Guid? ActorId { get; init; }
    public string? Action { get; init; }
    public string? EntityType { get; init; }
    public DateTime? FromUtc { get; init; }
    public DateTime? ToUtc { get; init; }
    public int Limit { get; init; } = DefaultLimit;

    public void EnsureValid()
    {
        Guard.AgainstOutOfRange(Limit, 1, MaxLimit, "Limit", nameof(Limit));

        if (FromUtc.HasValue && ToUtc.HasValue && ToUtc.Value < FromUtc.Value)
            throw new ArgumentException("End date/time cannot be earlier than start date/time.");
    }
}