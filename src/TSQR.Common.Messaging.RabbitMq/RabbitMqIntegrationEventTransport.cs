using System.Diagnostics;
using System.Globalization;
using System.Text;
using RabbitMQ.Client;

namespace TSQR.Common.Messaging.RabbitMq;

public sealed class RabbitMqIntegrationEventTransport : IIntegrationEventTransport
{
    public const string ExchangeName = "tsqr.integration-events";
    public const string EventVersionHeader = "event-version";
    public const string CommunityIdHeader = "community_id";

    private readonly IRabbitMqPublishChannel _channel;

    public RabbitMqIntegrationEventTransport(IRabbitMqPublishChannel channel) => _channel = channel;

    public async Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var properties = new BasicProperties
        {
            MessageId = message.EventId.ToString(),
            Type = message.EventType,
            Timestamp = new AmqpTimestamp(new DateTimeOffset(DateTime.SpecifyKind(message.OccurredOn, DateTimeKind.Utc)).ToUnixTimeSeconds()),
            CorrelationId = message.CorrelationId,
            DeliveryMode = DeliveryModes.Persistent,
            ContentType = "application/json",
            Headers = BuildHeaders(message),
        };

        var confirmed = await _channel.TryPublishAsync(
            ExchangeName,
            message.EventType,
            properties,
            Encoding.UTF8.GetBytes(message.Payload),
            cancellationToken);

        if (!confirmed)
        {
            throw new IntegrationEventPublishException(
                $"The broker did not confirm integration event {message.EventId} of type {message.EventType}.");
        }
    }

    private static Dictionary<string, object?> BuildHeaders(OutboxMessage message)
    {
        var headers = new Dictionary<string, object?>
        {
            [EventVersionHeader] = message.EventVersion.ToString(CultureInfo.InvariantCulture),
        };

        if (message.CommunityId is { } communityId)
        {
            headers[CommunityIdHeader] = communityId.ToString(CultureInfo.InvariantCulture);
        }

        DistributedContextPropagator.Current.Inject(
            Activity.Current,
            headers,
            static (carrier, name, value) => ((Dictionary<string, object?>)carrier!)[name] = value);

        return headers;
    }
}
