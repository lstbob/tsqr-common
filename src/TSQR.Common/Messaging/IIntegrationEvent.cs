namespace TSQR.Common.Messaging;

/// <summary>
/// Contract for an event that crosses a bounded context / service boundary.
/// </summary>
public interface IIntegrationEvent
{
    /// <summary>Stable identifier used for idempotency and deduplication.</summary>
    Guid EventId { get; }

    /// <summary>UTC timestamp for when the event was created.</summary>
    DateTime OccurredOn { get; }

    /// <summary>Version of the event contract.</summary>
    int EventVersion => 1;

    /// <summary>Community the event belongs to, when it is community-scoped.</summary>
    int? CommunityId => null;

    /// <summary>Correlation id of the request or flow that produced the event.</summary>
    string? CorrelationId => null;
}

/// <summary>
/// Convenience base record for integration events.
/// </summary>
public abstract record IntegrationEvent : IIntegrationEvent
{
    public Guid EventId { get; init; } = Guid.NewGuid();
    public DateTime OccurredOn { get; init; } = DateTime.UtcNow;
    public int EventVersion { get; init; } = 1;
    public int? CommunityId { get; init; }
    public string? CorrelationId { get; init; }
}
