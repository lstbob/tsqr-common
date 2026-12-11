namespace TSQR.Common.Messaging.RabbitMq;

public sealed record IntegrationEventConsumerTopology(
    string QueueName,
    string DeadLetterExchangeName,
    string DeadLetterQueueName,
    IReadOnlyDictionary<string, object?> QueueArguments,
    IReadOnlyCollection<string> RoutingKeys)
{
    public static IntegrationEventConsumerTopology Create(
        IntegrationEventConsumerOptions options,
        IntegrationEventHandlerRegistry registry)
    {
        var queue = $"{options.ServiceName}.integration-events";
        var dlx = $"{queue}.dlx";
        return new IntegrationEventConsumerTopology(
            queue,
            dlx,
            $"{queue}.dlq",
            new Dictionary<string, object?>
            {
                ["x-queue-type"] = "quorum",
                ["x-delivery-limit"] = options.DeliveryLimit,
                ["x-dead-letter-exchange"] = dlx,
            },
            registry.EventNames);
    }
}
