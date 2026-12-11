namespace TSQR.Common.Messaging.RabbitMq;

public sealed record IncomingIntegrationEvent(string? MessageId, string? EventType, ReadOnlyMemory<byte> Body);
