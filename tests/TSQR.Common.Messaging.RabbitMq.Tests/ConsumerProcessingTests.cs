using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TSQR.Common.Messaging;

namespace TSQR.Common.Messaging.RabbitMq.Tests;

public class ConsumerProcessingTests
{
    private readonly ConsumerProbe _probe = new();

    private IntegrationEventProcessor Build(bool second = false)
    {
        var services = new ServiceCollection();
        services.AddSingleton(_probe);
        services.AddScoped<IInboxUnitOfWork, RecordingUnitOfWork>();
        services.AddScoped<IInboxStore, InMemoryInboxStore>();
        services.AddIntegrationEventHandler<ToolLoaned, ProbeHandlerA>();
        if (second)
        {
            services.AddIntegrationEventHandler<ToolLoaned, ProbeHandlerB>();
        }

        var provider = services.BuildServiceProvider();
        return new IntegrationEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetRequiredService<IntegrationEventHandlerRegistry>(),
            Options.Create(new IntegrationEventConsumerOptions { ServiceName = "support" }),
            NullLogger<IntegrationEventProcessor>.Instance);
    }

    private static IncomingIntegrationEvent Message(
        Guid id,
        string body = "{\"toolId\":7}",
        string type = "tool.loaned.v1") =>
        new(id.ToString(), type, Encoding.UTF8.GetBytes(body));

    [Fact]
    public async Task A_new_event_runs_begin_inbox_handler_commit_and_acks()
    {
        var id = Guid.NewGuid();

        var outcome = await Build().ProcessAsync(Message(id), CancellationToken.None);

        Assert.Equal(IntegrationEventConsumeOutcome.Ack, outcome);
        Assert.Equal(
            new[] { "begin", $"tryBegin:{id}:support", "handleA:7", "commit" },
            _probe.Log.ToArray());
    }

    [Fact]
    public async Task The_payload_is_read_with_web_json_defaults()
    {
        await Build().ProcessAsync(Message(Guid.NewGuid(), "{\"toolId\":7}"), CancellationToken.None);

        Assert.Equal(7, Assert.Single(_probe.Received).ToolId);
    }

    [Fact]
    public async Task The_service_name_is_the_inbox_consumer()
    {
        var id = Guid.NewGuid();

        await Build().ProcessAsync(Message(id), CancellationToken.None);

        Assert.Contains($"{id}:support", _probe.Processed);
    }

    [Fact]
    public async Task An_already_processed_event_skips_the_handler_and_acks()
    {
        var id = Guid.NewGuid();
        _probe.Processed.Add($"{id}:support");

        var outcome = await Build().ProcessAsync(Message(id), CancellationToken.None);

        Assert.Equal(IntegrationEventConsumeOutcome.Ack, outcome);
        Assert.DoesNotContain(_probe.Log, e => e.StartsWith("handle"));
        Assert.Contains("rollback", _probe.Log);
        Assert.DoesNotContain("commit", _probe.Log);
    }

    [Fact]
    public async Task Every_handler_of_the_event_is_called()
    {
        await Build(second: true).ProcessAsync(Message(Guid.NewGuid()), CancellationToken.None);

        Assert.Contains("handleA:7", _probe.Log);
        Assert.Contains("handleB:7", _probe.Log);
    }

    [Fact]
    public async Task A_failing_handler_rolls_back_and_retries()
    {
        _probe.HandlerFailure = new InvalidOperationException("boom");

        var outcome = await Build().ProcessAsync(Message(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(IntegrationEventConsumeOutcome.Retry, outcome);
        Assert.Contains("rollback", _probe.Log);
        Assert.DoesNotContain("commit", _probe.Log);
    }

    [Fact]
    public async Task A_failing_commit_rolls_back_and_retries()
    {
        _probe.CommitFailure = new InvalidOperationException("commit failed");

        var outcome = await Build().ProcessAsync(Message(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(IntegrationEventConsumeOutcome.Retry, outcome);
        Assert.Contains("rollback", _probe.Log);
    }

    [Fact]
    public async Task A_cancelled_token_retries()
    {
        using var cts = new CancellationTokenSource();
        _probe.CancelInHandler = cts;

        var outcome = await Build().ProcessAsync(Message(Guid.NewGuid()), cts.Token);

        Assert.Equal(IntegrationEventConsumeOutcome.Retry, outcome);
        Assert.Contains("rollback", _probe.Log);
        Assert.DoesNotContain("commit", _probe.Log);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-guid")]
    public async Task A_missing_or_invalid_message_id_is_dead_lettered(string? messageId)
    {
        var message = new IncomingIntegrationEvent(
            messageId,
            "tool.loaned.v1",
            Encoding.UTF8.GetBytes("{\"toolId\":7}"));

        var outcome = await Build().ProcessAsync(message, CancellationToken.None);

        Assert.Equal(IntegrationEventConsumeOutcome.DeadLetter, outcome);
        Assert.Empty(_probe.Log);
    }

    [Fact]
    public async Task An_unknown_event_type_is_dead_lettered()
    {
        var outcome = await Build().ProcessAsync(
            Message(Guid.NewGuid(), type: "x.y.v1"),
            CancellationToken.None);

        Assert.Equal(IntegrationEventConsumeOutcome.DeadLetter, outcome);
        Assert.Empty(_probe.Log);
    }

    [Theory]
    [InlineData("{not json")]
    [InlineData("null")]
    public async Task An_unreadable_body_is_dead_lettered(string body)
    {
        var outcome = await Build().ProcessAsync(
            Message(Guid.NewGuid(), body),
            CancellationToken.None);

        Assert.Equal(IntegrationEventConsumeOutcome.DeadLetter, outcome);
        Assert.Empty(_probe.Log);
    }
}
