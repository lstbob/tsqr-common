using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using RabbitMQ.Client;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using TSQR.Common.Messaging;

namespace TSQR.Common.Messaging.RabbitMq.Tests;

public sealed class ConsumerFixture : IAsyncLifetime
{
    public RabbitMqContainer Rabbit { get; } = new RabbitMqBuilder("rabbitmq:4.4.2-management@sha256:55a4d0c7057da93a9888eaba861745a673c863b6fd161e2bb01f0de4802c1df5").Build();
    public PostgreSqlContainer Postgres { get; } = new PostgreSqlBuilder("postgres:16").Build();

    public async Task InitializeAsync()
    {
        await Task.WhenAll(Rabbit.StartAsync(), Postgres.StartAsync());
        await using var connection = new NpgsqlConnection(Postgres.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "create table integration_event_inbox (event_id uuid not null, consumer text not null, processed_at timestamptz not null default now(), primary key (event_id, consumer));" +
            "create table handled_events (id serial primary key, event_id uuid not null);",
            connection);
        await command.ExecuteNonQueryAsync();
    }

    public async Task DisposeAsync()
    {
        await Rabbit.DisposeAsync();
        await Postgres.DisposeAsync();
    }
}

public class ConsumerIntegrationTests : IClassFixture<ConsumerFixture>
{
    private const string Exchange = "tsqr.integration-events";
    private readonly ConsumerFixture _fixture;

    public ConsumerIntegrationTests(ConsumerFixture fixture) => _fixture = fixture;

    private static string NewService() => "svc" + Guid.NewGuid().ToString("N")[..12];

    private ServiceProvider BuildProvider(
        string service,
        Action<IServiceCollection> handlers,
        int? deliveryLimit = null,
        CallCounter? counter = null)
    {
        var uri = new Uri(_fixture.Rabbit.GetConnectionString());
        var config = ConsumerTestConfig.Config(
            serviceName: service,
            deliveryLimit: deliveryLimit?.ToString(),
            host: uri.Host,
            port: uri.Port.ToString(),
            user: "rabbitmq",
            password: "rabbitmq");
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(new PgSettings(_fixture.Postgres.GetConnectionString()));
        services.AddSingleton(counter ?? new CallCounter());
        services.AddScoped<NpgsqlInboxUnitOfWork>();
        services.AddScoped<IInboxUnitOfWork>(sp => sp.GetRequiredService<NpgsqlInboxUnitOfWork>());
        services.AddScoped<IInboxStore, NpgsqlInboxStore>();
        services.AddTsqrIntegrationEventConsumer(config);
        handlers(services);
        return services.BuildServiceProvider();
    }

    private static Task StartAsync(ServiceProvider provider) =>
        Task.WhenAll(provider.GetServices<IHostedService>().Select(s => s.StartAsync(CancellationToken.None)));

    private static Task StopAsync(ServiceProvider provider) =>
        Task.WhenAll(provider.GetServices<IHostedService>().Select(s => s.StopAsync(CancellationToken.None)));

    private async Task<IConnection> ConnectAsync() =>
        await new ConnectionFactory { Uri = new Uri(_fixture.Rabbit.GetConnectionString()) }.CreateConnectionAsync();

    private static async Task PublishAsync(IChannel channel, string eventName, Guid id)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(
            new { eventId = id, occurredOn = DateTime.UtcNow },
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var properties = new BasicProperties
        {
            MessageId = id.ToString(),
            Type = eventName,
            DeliveryMode = DeliveryModes.Persistent,
        };
        await channel.BasicPublishAsync(Exchange, eventName, false, properties, body);
    }

    private async Task<long> ScalarAsync(string sql, params (string, object)[] args)
    {
        await using var connection = new NpgsqlConnection(_fixture.Postgres.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in args)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return (long)(await command.ExecuteScalarAsync())!;
    }

    private static async Task<uint> MessageCountAsync(IChannel channel, string queue) =>
        (await channel.QueueDeclarePassiveAsync(queue)).MessageCount;

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (!await condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("Condition not met within 30 seconds.");
            }

            await Task.Delay(100);
        }
    }

    [Fact]
    public async Task A_duplicate_message_calls_the_handler_once()
    {
        var service = NewService();
        var id = Guid.NewGuid();
        using var provider = BuildProvider(service, s =>
        {
            s.AddIntegrationEventHandler<DupEvent, RecordingDbHandler<DupEvent>>();
        });
        await StartAsync(provider);
        await using var connection = await ConnectAsync();
        await using var channel = await connection.CreateChannelAsync();

        await PublishAsync(channel, "test.dup.v1", id);
        await PublishAsync(channel, "test.dup.v1", id);

        var queue = $"{service}.integration-events";
        await WaitUntilAsync(async () =>
            await ScalarAsync("select count(*) from handled_events where event_id = @e", ("e", id)) >= 1
            && await MessageCountAsync(channel, queue) == 0);
        await WaitUntilAsync(async () =>
        {
            await Task.Delay(300);
            return await MessageCountAsync(channel, queue) == 0;
        });

        Assert.Equal(1, await ScalarAsync("select count(*) from handled_events where event_id = @e", ("e", id)));
        Assert.Equal(
            1,
            await ScalarAsync(
                "select count(*) from integration_event_inbox where event_id = @e and consumer = @c",
                ("e", id),
                ("c", service)));
        await StopAsync(provider);
    }

    [Fact]
    public async Task A_handler_that_always_fails_sends_the_message_to_the_dlq_after_the_limit()
    {
        var service = NewService();
        var id = Guid.NewGuid();
        var counter = new CallCounter();
        using var provider = BuildProvider(
            service,
            s => s.AddIntegrationEventHandler<FailEvent, AlwaysFailingHandler<FailEvent>>(),
            deliveryLimit: 2,
            counter: counter);
        await StartAsync(provider);
        await using var connection = await ConnectAsync();
        await using var channel = await connection.CreateChannelAsync();

        await PublishAsync(channel, "test.fail.v1", id);

        var dlq = $"{service}.integration-events.dlq";
        await WaitUntilAsync(async () => await MessageCountAsync(channel, dlq) == 1);

        Assert.Equal(0u, await MessageCountAsync(channel, $"{service}.integration-events"));
        Assert.Equal(
            0,
            await ScalarAsync("select count(*) from integration_event_inbox where event_id = @e", ("e", id)));
        Assert.InRange(counter.Calls, 1, 3);
        await StopAsync(provider);
    }

    [Fact]
    public async Task A_stopped_consumer_gets_the_messages_that_arrived_while_it_was_down()
    {
        var service = NewService();
        var ids = Enumerable.Range(0, 3).Select(_ => Guid.NewGuid()).ToArray();
        void Register(IServiceCollection s) =>
            s.AddIntegrationEventHandler<ReplayEvent, RecordingDbHandler<ReplayEvent>>();

        using (var first = BuildProvider(service, Register))
        {
            await StartAsync(first);
            await StopAsync(first);
        }

        await using var connection = await ConnectAsync();
        await using var channel = await connection.CreateChannelAsync();
        foreach (var id in ids)
        {
            await PublishAsync(channel, "test.replay.v1", id);
        }

        using var second = BuildProvider(service, Register);
        await StartAsync(second);

        await WaitUntilAsync(async () =>
        {
            foreach (var id in ids)
            {
                if (await ScalarAsync("select count(*) from handled_events where event_id = @e", ("e", id)) != 1)
                {
                    return false;
                }
            }

            return true;
        });
        await StopAsync(second);
    }

    [Fact]
    public async Task The_queues_and_bindings_are_declared_at_start()
    {
        var service = NewService();
        using var provider = BuildProvider(
            service,
            s => s.AddIntegrationEventHandler<TopologyEvent, RecordingDbHandler<TopologyEvent>>(),
            deliveryLimit: 4);
        await StartAsync(provider);
        await using var connection = await ConnectAsync();
        await using var channel = await connection.CreateChannelAsync();
        var queue = $"{service}.integration-events";

        await channel.QueueDeclarePassiveAsync(queue);
        await channel.QueueDeclarePassiveAsync($"{queue}.dlq");
        await channel.QueueDeclareAsync(
            queue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-queue-type"] = "quorum",
                ["x-delivery-limit"] = 4,
                ["x-dead-letter-exchange"] = $"{queue}.dlx",
            });
        var id = Guid.NewGuid();
        await PublishAsync(channel, "test.topology.v1", id);
        await WaitUntilAsync(async () =>
            await ScalarAsync("select count(*) from handled_events where event_id = @e", ("e", id)) == 1);
        await StopAsync(provider);
    }
}
