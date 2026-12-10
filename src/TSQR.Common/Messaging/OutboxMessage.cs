using System.Text.Json.Serialization;

namespace TSQR.Common.Messaging;

/// <summary>
/// Persisted integration-event envelope. The event id is also the idempotency
/// key used by consumers.
/// </summary>
public sealed record OutboxMessage
{
    [JsonConstructor]
    public OutboxMessage(
        Guid EventId,
        string EventType,
        string Payload,
        DateTime OccurredOn,
        int Attempts = 0,
        string? LastError = null,
        int EventVersion = 1,
        int? CommunityId = null,
        string? CorrelationId = null)
    {
        this.EventId = EventId;
        this.EventType = EventType;
        this.Payload = Payload;
        this.OccurredOn = OccurredOn;
        this.Attempts = Attempts;
        this.LastError = LastError;
        this.EventVersion = EventVersion;
        this.CommunityId = CommunityId;
        this.CorrelationId = CorrelationId;
    }

    public OutboxMessage(
        Guid eventId,
        string eventType,
        string payload,
        DateTime occurredOn,
        int attempts,
        string? lastError)
        : this(eventId, eventType, payload, occurredOn, attempts, lastError, 1, null, null)
    {
    }

    public Guid EventId { get; init; }
    public string EventType { get; init; }
    public string Payload { get; init; }
    public DateTime OccurredOn { get; init; }
    public int Attempts { get; init; }
    public string? LastError { get; init; }
    public int EventVersion { get; init; }
    public int? CommunityId { get; init; }
    public string? CorrelationId { get; init; }
}
