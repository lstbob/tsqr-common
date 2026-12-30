using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using Testcontainers.RabbitMq;
using TSQR.Common.Messaging;

namespace TSQR.Common.Messaging.RabbitMq.Tests;

public class RabbitMqIntegrationTests : IAsyncLifetime
{
    private const string Exchange = "tsqr.integration-events";
    private readonly RabbitMqContainer _container = new RabbitMqBuilder("rabbitmq:4.4.2-management@sha256:55a4d0c7057da93a9888eaba861745a673c863b6fd161e2bb01f0de4802c1df5").Build();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    private ServiceProvider BuildProvider()
    {
        var uri = new Uri(_container.GetConnectionString());
        var config = TestSupport.Config(
            host: uri.Host,
            port: uri.Port.ToString(),
            user: "rabbitmq",
            password: "rabbitmq",
            vhost: "/");
        var services = new ServiceCollection();
        services.AddTsqrRabbitMqTransport(config);
        return services.BuildServiceProvider();
    }

    private async Task<IConnection> ConnectAsync()
    {
        var factory = new ConnectionFactory { Uri = new Uri(_container.GetConnectionString()) };
        return await factory.CreateConnectionAsync();
    }

    private static Task StartHostedAsync(ServiceProvider provider) =>
        Task.WhenAll(provider.GetServices<IHostedService>().Select(s => s.StartAsync(CancellationToken.None)));

    [Fact]
    public async Task A_message_published_to_a_real_broker_arrives_with_the_correct_properties()
    {
        using var provider = BuildProvider();
        await StartHostedAsync(provider);
        await using var connection = await ConnectAsync();
        await using var channel = await connection.CreateChannelAsync();
        var queue = (await channel.QueueDeclareAsync()).QueueName;
        await channel.QueueBindAsync(queue, Exchange, "#");
        var id = Guid.NewGuid();
        var occurred = new DateTime(2025, 3, 4, 5, 6, 7, DateTimeKind.Utc);
        var message = TestSupport.Message(
            type: "community.member-joined.v1",
            eventId: id,
            occurredOn: occurred,
            version: 3,
            communityId: 42,
            correlationId: "abc-123");

        await provider.GetRequiredService<IIntegrationEventTransport>().PublishAsync(message);

        var result = await channel.BasicGetAsync(queue, true);
        Assert.NotNull(result);
        Assert.Equal("community.member-joined.v1", result!.RoutingKey);
        Assert.Equal(Exchange, result.Exchange);
        Assert.Equal("{\"name\":\"anna\"}", System.Text.Encoding.UTF8.GetString(result.Body.ToArray()));
        var props = result.BasicProperties;
        Assert.Equal(id, Guid.Parse(props.MessageId!));
        Assert.Equal("community.member-joined.v1", props.Type);
        Assert.Equal(new DateTimeOffset(occurred).ToUnixTimeSeconds(), props.Timestamp.UnixTime);
        Assert.Equal("abc-123", props.CorrelationId);
        Assert.Equal(DeliveryModes.Persistent, props.DeliveryMode);
        Assert.Equal("3", TestSupport.AsString(props.Headers!["event-version"]));
        Assert.Equal("42", TestSupport.AsString(props.Headers["community_id"]));
    }

    [Fact]
    public async Task The_exchange_is_declared_at_start_up()
    {
        using var provider = BuildProvider();
        await using var connection = await ConnectAsync();
        await using var channel = await connection.CreateChannelAsync();

        await StartHostedAsync(provider);

        await channel.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, durable: true, autoDelete: false);
    }

    [Fact]
    public async Task Declaring_the_exchange_twice_does_not_fail()
    {
        using var provider = BuildProvider();

        await StartHostedAsync(provider);
        await StartHostedAsync(provider);
    }

    [Fact]
    public async Task A_message_with_no_bound_queue_is_confirmed()
    {
        using var provider = BuildProvider();
        await StartHostedAsync(provider);
        var transport = provider.GetRequiredService<IIntegrationEventTransport>();

        await transport.PublishAsync(TestSupport.Message(type: "nobody.listens.v1"));
    }

    [Fact]
    public async Task A_missing_confirm_against_a_real_broker_raises_an_error()
    {
        using var provider = BuildProvider();
        var transport = provider.GetRequiredService<IIntegrationEventTransport>();
        await _container.StopAsync();

        await Assert.ThrowsAnyAsync<Exception>(
            () => transport.PublishAsync(TestSupport.Message()));
    }
}
