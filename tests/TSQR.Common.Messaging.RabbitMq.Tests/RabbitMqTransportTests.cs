using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TSQR.Common.Messaging;

namespace TSQR.Common.Messaging.RabbitMq.Tests;

public class RabbitMqTransportTests
{
    [Fact]
    public async Task The_event_type_is_the_routing_key()
    {
        var channel = new FakePublishChannel();
        var transport = TestSupport.TransportWith(channel);

        await transport.PublishAsync(TestSupport.Message(type: "community.member-joined.v1"));

        var call = Assert.Single(channel.Calls);
        Assert.Equal("tsqr.integration-events", call.Exchange);
        Assert.Equal("community.member-joined.v1", call.RoutingKey);
    }

    [Fact]
    public async Task Identity_and_timing_are_set_as_AMQP_properties()
    {
        var channel = new FakePublishChannel();
        var transport = TestSupport.TransportWith(channel);
        var id = Guid.NewGuid();
        var occurred = new DateTime(2025, 3, 4, 5, 6, 7, DateTimeKind.Utc);

        await transport.PublishAsync(TestSupport.Message(type: "a.b.v1", eventId: id, occurredOn: occurred));

        var props = Assert.Single(channel.Calls).Properties;
        Assert.Equal(id, Guid.Parse(props.MessageId!));
        Assert.Equal("a.b.v1", props.Type);
        Assert.Equal(new DateTimeOffset(occurred).ToUnixTimeSeconds(), props.Timestamp.UnixTime);
        Assert.Equal(RabbitMQ.Client.DeliveryModes.Persistent, props.DeliveryMode);
    }

    [Fact]
    public async Task The_payload_is_the_body()
    {
        var channel = new FakePublishChannel();
        var transport = TestSupport.TransportWith(channel);

        await transport.PublishAsync(TestSupport.Message(payload: "{\"name\":\"anna\"}"));

        Assert.Equal("{\"name\":\"anna\"}", Encoding.UTF8.GetString(Assert.Single(channel.Calls).Body));
    }

    [Fact]
    public async Task The_correlation_id_is_set()
    {
        var channel = new FakePublishChannel();
        var transport = TestSupport.TransportWith(channel);

        await transport.PublishAsync(TestSupport.Message(correlationId: "abc-123"));

        Assert.Equal("abc-123", Assert.Single(channel.Calls).Properties.CorrelationId);
    }

    [Fact]
    public async Task The_event_version_is_a_header()
    {
        var channel = new FakePublishChannel();
        var transport = TestSupport.TransportWith(channel);

        await transport.PublishAsync(TestSupport.Message(version: 2));

        var headers = Assert.Single(channel.Calls).Properties.Headers!;
        Assert.Equal("2", TestSupport.AsString(headers["event-version"]));
    }

    [Fact]
    public async Task The_community_is_a_header()
    {
        var channel = new FakePublishChannel();
        var transport = TestSupport.TransportWith(channel);

        await transport.PublishAsync(TestSupport.Message(communityId: 42));

        var headers = Assert.Single(channel.Calls).Properties.Headers!;
        Assert.Equal("42", TestSupport.AsString(headers["community_id"]));
    }

    [Fact]
    public async Task Missing_community_and_correlation_id_are_omitted()
    {
        var channel = new FakePublishChannel();
        var transport = TestSupport.TransportWith(channel);

        await transport.PublishAsync(TestSupport.Message(communityId: null, correlationId: null));

        var props = Assert.Single(channel.Calls).Properties;
        Assert.False(props.Headers?.ContainsKey("community_id") ?? false);
        Assert.Null(props.CorrelationId);
    }

    [Fact]
    public async Task A_confirmed_publish_completes()
    {
        var channel = new FakePublishChannel(confirm: true);
        var transport = TestSupport.TransportWith(channel);

        await transport.PublishAsync(TestSupport.Message());

        Assert.Single(channel.Calls);
    }

    [Fact]
    public async Task A_missing_confirm_raises_an_error()
    {
        var channel = new FakePublishChannel(confirm: false);
        var transport = TestSupport.TransportWith(channel);

        await Assert.ThrowsAsync<IntegrationEventPublishException>(
            () => transport.PublishAsync(TestSupport.Message()));
    }

    [Fact]
    public async Task A_cancelled_token_is_honoured()
    {
        var channel = new FakePublishChannel();
        var transport = TestSupport.TransportWith(channel);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => transport.PublishAsync(TestSupport.Message(), cts.Token));
    }

    [Fact]
    public async Task The_trace_context_travels_in_the_message_headers()
    {
        using var source = new ActivitySource("TSQR.Tests.Trace");
        using var listener = new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(listener);
        var channel = new FakePublishChannel();
        var transport = TestSupport.TransportWith(channel);

        using var activity = source.StartActivity("outer");
        Assert.NotNull(activity);
        await transport.PublishAsync(TestSupport.Message());

        var headers = Assert.Single(channel.Calls).Properties.Headers!;
        var traceparent = TestSupport.AsString(headers["traceparent"]);
        Assert.NotNull(traceparent);
        Assert.Contains(activity!.TraceId.ToHexString(), traceparent);
    }

    [Fact]
    public async Task No_activity_means_no_trace_header()
    {
        var previous = Activity.Current;
        Activity.Current = null;
        try
        {
            var channel = new FakePublishChannel();
            var transport = TestSupport.TransportWith(channel);

            await transport.PublishAsync(TestSupport.Message());

            var headers = Assert.Single(channel.Calls).Properties.Headers;
            Assert.False(headers?.ContainsKey("traceparent") ?? false);
        }
        finally
        {
            Activity.Current = previous;
        }
    }

    [Fact]
    public void The_transport_is_registered_from_configuration()
    {
        var services = new ServiceCollection();
        services.AddTsqrRabbitMqTransport(
            TestSupport.Config("rabbit.example", "5673", "anna", "s3cret", "tsqr"));
        using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<RabbitMqOptions>>().Value;

        Assert.Equal("rabbit.example", options.Host);
        Assert.Equal(5673, options.Port);
        Assert.Equal("anna", options.User);
        Assert.Equal("s3cret", options.Password);
        Assert.Equal("tsqr", options.VirtualHost);
        Assert.NotNull(provider.GetRequiredService<IIntegrationEventTransport>());
    }

    [Theory]
    [InlineData("Host")]
    [InlineData("User")]
    [InlineData("Password")]
    public void A_missing_required_setting_fails_validation(string setting)
    {
        var services = new ServiceCollection();
        services.AddTsqrRabbitMqTransport(TestSupport.Config(
            host: setting == "Host" ? null : "localhost",
            user: setting == "User" ? null : "guest",
            password: setting == "Password" ? null : "guest"));
        using var provider = services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<RabbitMqOptions>>().Value);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public void DeclareTopology_is_read_from_the_configuration(string? value, bool expected)
    {
        var configuration = TestSupport.Config();
        if (value is not null)
        {
            configuration["RabbitMq:DeclareTopology"] = value;
        }

        foreach (var services in new[]
        {
            new ServiceCollection().AddTsqrRabbitMqTransport(configuration),
            new ServiceCollection().AddTsqrIntegrationEventConsumer(configuration),
        })
        {
            using var provider = services.BuildServiceProvider();
            Assert.Equal(expected, provider.GetRequiredService<IOptions<RabbitMqOptions>>().Value.DeclareTopology);
        }
    }

    [Fact]
    public void TSQR_Common_stays_free_of_the_RabbitMQ_client()
    {
        var references = typeof(OutboxMessage).Assembly.GetReferencedAssemblies();

        Assert.DoesNotContain(references, r => r.Name == "RabbitMQ.Client");
    }
}
