using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using TSQR.Common.Messaging;
using TSQR.Common.Messaging.RabbitMq;

namespace TSQR.Common.Messaging.RabbitMq.Tests;

internal sealed record PublishedCall(
    string Exchange,
    string RoutingKey,
    BasicProperties Properties,
    byte[] Body);

internal sealed class FakePublishChannel : IRabbitMqPublishChannel
{
    private readonly bool _confirm;

    public FakePublishChannel(bool confirm = true) => _confirm = confirm;

    public List<PublishedCall> Calls { get; } = new();

    public Task<bool> TryPublishAsync(
        string exchange,
        string routingKey,
        BasicProperties properties,
        ReadOnlyMemory<byte> body,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Calls.Add(new PublishedCall(exchange, routingKey, properties, body.ToArray()));
        return Task.FromResult(_confirm);
    }
}

internal static class TestSupport
{
    public static IConfiguration Config(
        string? host = "localhost",
        string? port = "5672",
        string? user = "guest",
        string? password = "guest",
        string? vhost = "/")
    {
        var values = new Dictionary<string, string?>
        {
            ["RabbitMq:Host"] = host,
            ["RabbitMq:Port"] = port,
            ["RabbitMq:User"] = user,
            ["RabbitMq:Password"] = password,
            ["RabbitMq:VirtualHost"] = vhost,
        };
        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    public static ServiceProvider ProviderWith(FakePublishChannel channel)
    {
        var services = new ServiceCollection();
        services.AddTsqrRabbitMqTransport(Config());
        services.AddSingleton<IRabbitMqPublishChannel>(channel);
        return services.BuildServiceProvider();
    }

    public static IIntegrationEventTransport TransportWith(FakePublishChannel channel) =>
        ProviderWith(channel).GetRequiredService<IIntegrationEventTransport>();

    public static OutboxMessage Message(
        string type = "community.member-joined.v1",
        string payload = "{\"name\":\"anna\"}",
        int version = 1,
        int? communityId = null,
        string? correlationId = null,
        Guid? eventId = null,
        DateTime? occurredOn = null) =>
        new(
            eventId ?? Guid.NewGuid(),
            type,
            payload,
            occurredOn ?? new DateTime(2025, 3, 4, 5, 6, 7, DateTimeKind.Utc),
            0,
            null,
            version,
            communityId,
            correlationId);

    public static string? AsString(object? value) => value switch
    {
        null => null,
        byte[] bytes => System.Text.Encoding.UTF8.GetString(bytes),
        _ => value.ToString(),
    };
}
