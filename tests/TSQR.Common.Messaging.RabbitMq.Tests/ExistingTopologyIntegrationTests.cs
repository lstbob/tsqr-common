using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using Testcontainers.RabbitMq;

namespace TSQR.Common.Messaging.RabbitMq.Tests;

public sealed class ExistingTopologyFixture : IAsyncLifetime
{
    public const string LimitedUser = "billing";
    public const string LimitedValue = "dummy-broker-value";

    public RabbitMqContainer Rabbit { get; } = new RabbitMqBuilder("rabbitmq:4.4.2-management@sha256:55a4d0c7057da93a9888eaba861745a673c863b6fd161e2bb01f0de4802c1df5").Build();

    public async Task InitializeAsync()
    {
        await Rabbit.StartAsync();
        await CtlAsync("add_user", LimitedUser, LimitedValue);
        await CtlAsync(
            "set_permissions", LimitedUser, "^$", @"^tsqr\.integration-events$", @"^billing\.integration-events(\.dlq)?$");
    }

    public Task DisposeAsync() => Rabbit.DisposeAsync().AsTask();

    public async Task<string> CtlAsync(params string[] args)
    {
        var result = await Rabbit.ExecAsync(["rabbitmqctl", .. args]);
        Assert.True(result.ExitCode == 0, result.Stderr);
        return result.Stdout;
    }
}

public sealed class ExistingTopologyIntegrationTests(ExistingTopologyFixture fixture)
    : IClassFixture<ExistingTopologyFixture>, IAsyncLifetime
{
    private const string Exchange = "tsqr.integration-events";
    private const string Service = "billing";
    private const string Queue = $"{Service}.integration-events";
    private const string Dlx = $"{Queue}.dlx";
    private const string Dlq = $"{Queue}.dlq";
    private const string EventName = "tool.loaned.v1";
    private IConnection _admin = null!;

    public async Task InitializeAsync()
    {
        _admin = await new ConnectionFactory { Uri = new Uri(fixture.Rabbit.GetConnectionString()) }.CreateConnectionAsync();
        await using var channel = await _admin.CreateChannelAsync();
        await channel.QueueDeleteAsync(Queue);
        await channel.QueueDeleteAsync(Dlq);
        await channel.ExchangeDeleteAsync(Dlx);
        await channel.ExchangeDeleteAsync(Exchange);
    }

    public Task DisposeAsync() => _admin.DisposeAsync().AsTask();

    [Fact]
    public async Task A_user_with_minimal_permissions_publishes_and_consumes()
    {
        await CreateTopologyAsync();
        var inbox = new MemoryInbox();
        using var provider = BuildProvider(inbox);
        await StartAsync(provider);

        var id = Guid.NewGuid();
        await provider.GetRequiredService<IIntegrationEventTransport>().PublishAsync(
            TestSupport.Message(
                type: EventName,
                payload: $$"""{"eventId":"{{id}}","occurredOn":"2025-03-04T05:06:07Z","toolId":7}""",
                eventId: id));

        var received = await inbox.Handled.Task.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(7, received.ToolId);
        await StopAsync(provider);
    }

    [Fact]
    public async Task The_limited_user_cannot_start_when_the_package_declares_the_topology()
    {
        await CreateTopologyAsync();
        using var provider = BuildProvider(new MemoryInbox(), declareTopology: true);

        var error = await Assert.ThrowsAsync<OperationInterruptedException>(() => StartAsync(provider));

        Assert.Equal(Constants.AccessRefused, error.ShutdownReason!.ReplyCode);
    }

    [Fact]
    public async Task The_start_adds_no_binding()
    {
        await CreateTopologyAsync(bind: false);
        using var provider = BuildProvider(new MemoryInbox());
        await StartAsync(provider);

        var bindings = await fixture.CtlAsync("-q", "list_bindings", "source_name", "destination_name");

        Assert.DoesNotContain($"{Exchange}\t{Queue}", bindings);
        await StopAsync(provider);
    }

    [Theory]
    [InlineData(Exchange)]
    [InlineData(Dlq)]
    [InlineData(Queue)]
    public async Task A_missing_resource_stops_the_consumer_with_an_error_that_names_it(string missing)
    {
        await CreateTopologyAsync(except: missing);
        using var provider = BuildProvider(new MemoryInbox(), publisher: false);

        var error = await Assert.ThrowsAsync<RabbitMqTopologyMissingException>(() => StartAsync(provider));

        Assert.Contains($"'{missing}'", error.Message);
    }

    [Fact]
    public async Task A_missing_exchange_stops_the_publisher_with_an_error_that_names_it()
    {
        using var provider = BuildProvider(new MemoryInbox(), consumer: false);

        var error = await Assert.ThrowsAsync<RabbitMqTopologyMissingException>(() => StartAsync(provider));

        Assert.Contains($"'{Exchange}'", error.Message);
    }

    private async Task CreateTopologyAsync(string? except = null, bool bind = true)
    {
        await using var channel = await _admin.CreateChannelAsync();
        if (except != Exchange)
        {
            await channel.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, true, false);
        }

        await channel.ExchangeDeclareAsync(Dlx, ExchangeType.Fanout, true, false);

        var quorum = new Dictionary<string, object?> { ["x-queue-type"] = "quorum" };
        if (except != Dlq)
        {
            await channel.QueueDeclareAsync(Dlq, true, false, false, quorum);
        }

        if (except != Queue)
        {
            await channel.QueueDeclareAsync(
                Queue, true, false, false, new Dictionary<string, object?>(quorum) { ["x-dead-letter-exchange"] = Dlx });
        }

        if (bind && except is null)
        {
            await channel.QueueBindAsync(Queue, Exchange, EventName);
        }
    }

    private ServiceProvider BuildProvider(
        MemoryInbox inbox, bool declareTopology = false, bool publisher = true, bool consumer = true)
    {
        var uri = new Uri(fixture.Rabbit.GetConnectionString());
        var configuration = ConsumerTestConfig.Config(
            Service,
            host: uri.Host,
            port: uri.Port.ToString(),
            user: ExistingTopologyFixture.LimitedUser,
            password: ExistingTopologyFixture.LimitedValue);
        if (!declareTopology)
        {
            configuration["RabbitMq:DeclareTopology"] = "false";
        }

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(inbox);
        services.AddSingleton<IInboxStore>(inbox);
        services.AddSingleton<IInboxUnitOfWork>(inbox);
        if (publisher)
        {
            services.AddTsqrRabbitMqTransport(configuration);
        }

        if (consumer)
        {
            services.AddTsqrIntegrationEventConsumer(configuration);
            services.AddIntegrationEventHandler<ToolLoaned, MemoryInboxHandler>();
        }

        return services.BuildServiceProvider();
    }

    private static async Task StartAsync(ServiceProvider provider)
    {
        foreach (var service in provider.GetServices<IHostedService>())
        {
            await service.StartAsync(CancellationToken.None);
        }
    }

    private static Task StopAsync(ServiceProvider provider) =>
        Task.WhenAll(provider.GetServices<IHostedService>().Select(s => s.StopAsync(CancellationToken.None)));

    private sealed class MemoryInbox : IInboxStore, IInboxUnitOfWork
    {
        public TaskCompletionSource<ToolLoaned> Handled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<bool> TryBeginAsync(Guid eventId, string consumer, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task BeginAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RollbackAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class MemoryInboxHandler(MemoryInbox inbox) : IIntegrationEventHandler<ToolLoaned>
    {
        public Task HandleAsync(ToolLoaned integrationEvent, CancellationToken cancellationToken = default)
        {
            inbox.Handled.TrySetResult(integrationEvent);
            return Task.CompletedTask;
        }
    }
}
