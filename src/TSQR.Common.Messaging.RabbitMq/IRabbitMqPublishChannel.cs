using RabbitMQ.Client;

namespace TSQR.Common.Messaging.RabbitMq;

public interface IRabbitMqPublishChannel
{
    /// <summary>Publishes one message and returns false when the broker does not confirm it.</summary>
    Task<bool> TryPublishAsync(
        string exchange,
        string routingKey,
        BasicProperties properties,
        ReadOnlyMemory<byte> body,
        CancellationToken ct);
}
