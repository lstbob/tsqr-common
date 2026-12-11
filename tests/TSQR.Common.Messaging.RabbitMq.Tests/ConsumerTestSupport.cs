using System.Collections.Concurrent;
using Microsoft.Extensions.Configuration;
using TSQR.Common.Messaging;

namespace TSQR.Common.Messaging.RabbitMq.Tests;

[IntegrationEventName("tool.loaned.v1")]
public sealed record ToolLoaned : IntegrationEvent
{
    public int ToolId { get; init; }
}

[IntegrationEventName("tool.returned.v1")]
public sealed record ToolReturned : IntegrationEvent
{
    public int ToolId { get; init; }
}

[IntegrationEventName("tool.loaned.v1")]
public sealed record OtherToolLoaned : IntegrationEvent;

public sealed record UnnamedEvent : IntegrationEvent;

public sealed class ProbeHandlerA : IIntegrationEventHandler<ToolLoaned>
{
    private readonly ConsumerProbe _probe;
    public ProbeHandlerA(ConsumerProbe probe) => _probe = probe;

    public Task HandleAsync(ToolLoaned integrationEvent, CancellationToken cancellationToken = default)
    {
        _probe.Log.Enqueue($"handleA:{integrationEvent.ToolId}");
        _probe.Received.Add(integrationEvent);
        if (_probe.HandlerFailure is not null)
        {
            throw _probe.HandlerFailure;
        }

        if (_probe.CancelInHandler is not null)
        {
            _probe.CancelInHandler.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
        }

        return Task.CompletedTask;
    }
}

public sealed class ProbeHandlerB : IIntegrationEventHandler<ToolLoaned>
{
    private readonly ConsumerProbe _probe;
    public ProbeHandlerB(ConsumerProbe probe) => _probe = probe;

    public Task HandleAsync(ToolLoaned integrationEvent, CancellationToken cancellationToken = default)
    {
        _probe.Log.Enqueue($"handleB:{integrationEvent.ToolId}");
        return Task.CompletedTask;
    }
}

public sealed class ReturnedHandler : IIntegrationEventHandler<ToolReturned>
{
    public Task HandleAsync(ToolReturned integrationEvent, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}

public sealed class ConsumerProbe
{
    public ConcurrentQueue<string> Log { get; } = new();
    public List<ToolLoaned> Received { get; } = new();
    public HashSet<string> Processed { get; } = new();
    public Exception? HandlerFailure { get; set; }
    public Exception? CommitFailure { get; set; }
    public CancellationTokenSource? CancelInHandler { get; set; }
}

internal static class ConsumerTestConfig
{
    public static IConfiguration Config(
        string? serviceName = "support",
        string? deliveryLimit = null,
        string? prefetchCount = null,
        string host = "localhost",
        string port = "5672",
        string user = "guest",
        string password = "guest")
    {
        var values = new Dictionary<string, string?>
        {
            ["RabbitMq:Host"] = host,
            ["RabbitMq:Port"] = port,
            ["RabbitMq:User"] = user,
            ["RabbitMq:Password"] = password,
            ["RabbitMq:VirtualHost"] = "/",
            ["RabbitMq:Consumer:ServiceName"] = serviceName,
            ["RabbitMq:Consumer:DeliveryLimit"] = deliveryLimit,
            ["RabbitMq:Consumer:PrefetchCount"] = prefetchCount,
        };
        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }
}
