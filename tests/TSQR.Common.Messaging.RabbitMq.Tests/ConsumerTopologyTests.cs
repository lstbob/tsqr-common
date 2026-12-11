using Microsoft.Extensions.DependencyInjection;
using TSQR.Common.Messaging;

namespace TSQR.Common.Messaging.RabbitMq.Tests;

public class ConsumerTopologyTests
{
    private static IntegrationEventConsumerTopology Build(string service, int limit, bool both)
    {
        var services = new ServiceCollection();
        services.AddIntegrationEventHandler<ToolLoaned, ProbeHandlerA>();
        if (both)
        {
            services.AddIntegrationEventHandler<ToolReturned, ReturnedHandler>();
        }

        using var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IntegrationEventHandlerRegistry>();
        var options = new IntegrationEventConsumerOptions { ServiceName = service, DeliveryLimit = limit };
        return IntegrationEventConsumerTopology.Create(options, registry);
    }

    [Fact]
    public void The_queue_names_derive_from_the_service_name()
    {
        var topology = Build("support", 5, false);

        Assert.Equal("support.integration-events", topology.QueueName);
        Assert.Equal("support.integration-events.dlx", topology.DeadLetterExchangeName);
        Assert.Equal("support.integration-events.dlq", topology.DeadLetterQueueName);
    }

    [Fact]
    public void The_queue_is_a_quorum_queue_with_a_delivery_limit_and_a_dead_letter_exchange()
    {
        var topology = Build("support", 3, false);

        Assert.Equal("quorum", topology.QueueArguments["x-queue-type"]);
        Assert.Equal(3, topology.QueueArguments["x-delivery-limit"]);
        Assert.Equal("support.integration-events.dlx", topology.QueueArguments["x-dead-letter-exchange"]);
    }

    [Fact]
    public void Each_registered_event_name_is_a_routing_key()
    {
        var topology = Build("support", 5, true);

        Assert.Equal(
            new[] { "tool.loaned.v1", "tool.returned.v1" },
            topology.RoutingKeys.OrderBy(k => k, StringComparer.Ordinal));
    }
}
