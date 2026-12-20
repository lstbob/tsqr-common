using System.Reflection;
using System.Text.Json;
using TSQR.Common.Messaging;

namespace TSQR.Common.DomainKernel.Tests.Messaging;

public sealed class IntegrationEventEnvelopeTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private sealed record PlainEvent : IntegrationEvent;

    private sealed record VersionedEvent : IntegrationEvent;

    [IntegrationEventName("communities.member-joined-community")]
    private sealed record MemberJoinedCommunity : IntegrationEvent;

    [IntegrationEventName("communities.member-joined-community")]
    private sealed record RenamedMemberJoined : IntegrationEvent;

    private sealed class RecordingStore : IOutboxStore
    {
        public List<OutboxMessage> Messages { get; } = [];

        public Task EnqueueAsync(OutboxMessage message, CancellationToken cancellationToken = default)
        {
            Messages.Add(message);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyCollection<OutboxMessage>> DequeueAsync(int batchSize, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyCollection<OutboxMessage>>([]);

        public Task MarkProcessedAsync(Guid eventId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task MarkFailedAsync(Guid eventId, string error, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class MinimalEvent : IIntegrationEvent
    {
        public Guid EventId { get; } = Guid.NewGuid();
        public DateTime OccurredOn { get; } = DateTime.UtcNow;
    }

    [Fact]
    public void A_new_integration_event_has_version_1()
    {
        Assert.Equal(1, new PlainEvent().EventVersion);
        IIntegrationEvent asInterface = new PlainEvent();
        Assert.Equal(1, asInterface.EventVersion);
    }

    [Fact]
    public void An_explicit_event_version_is_kept()
    {
        IIntegrationEvent e = new PlainEvent { EventVersion = 3 };

        Assert.Equal(3, e.EventVersion);
    }

    [Fact]
    public void A_new_integration_event_has_no_community_and_no_correlation_id()
    {
        IIntegrationEvent e = new PlainEvent();

        Assert.Null(e.CommunityId);
        Assert.Null(e.CorrelationId);
    }

    [Fact]
    public void A_community_and_a_correlation_id_are_kept()
    {
        IIntegrationEvent e = new PlainEvent { CommunityId = 42, CorrelationId = "abc-123" };

        Assert.Equal(42, e.CommunityId);
        Assert.Equal("abc-123", e.CorrelationId);
    }

    [Fact]
    public void An_implementation_without_the_new_members_reports_the_defaults()
    {
        IIntegrationEvent e = new MinimalEvent();

        Assert.Equal(1, e.EventVersion);
        Assert.Null(e.CommunityId);
        Assert.Null(e.CorrelationId);
    }

    [Fact]
    public async Task Publishing_copies_the_envelope_to_the_outbox_message()
    {
        var store = new RecordingStore();
        var bus = new OutboxCrossDomainEventBus(store);

        await bus.PublishAsync(new PlainEvent { EventVersion = 2, CommunityId = 42, CorrelationId = "abc-123" });

        var message = Assert.Single(store.Messages);
        Assert.Equal(2, message.EventVersion);
        Assert.Equal(42, message.CommunityId);
        Assert.Equal("abc-123", message.CorrelationId);
    }

    [Fact]
    public async Task Publishing_uses_the_stable_name_of_the_event()
    {
        var store = new RecordingStore();

        await new OutboxCrossDomainEventBus(store).PublishAsync(new MemberJoinedCommunity());

        Assert.Equal("communities.member-joined-community", Assert.Single(store.Messages).EventType);
    }

    [Fact]
    public async Task A_renamed_class_keeps_the_same_event_type()
    {
        var store = new RecordingStore();
        var bus = new OutboxCrossDomainEventBus(store);

        await bus.PublishAsync(new MemberJoinedCommunity());
        await bus.PublishAsync(new RenamedMemberJoined());

        Assert.Equal(2, store.Messages.Count);
        Assert.All(store.Messages, m => Assert.Equal("communities.member-joined-community", m.EventType));
    }

    [Fact]
    public async Task An_event_class_without_a_stable_name_keeps_the_CLR_full_name()
    {
        var store = new RecordingStore();

        await new OutboxCrossDomainEventBus(store).PublishAsync(new PlainEvent());

        Assert.Equal(typeof(PlainEvent).FullName, Assert.Single(store.Messages).EventType);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void An_empty_stable_name_is_refused(string? name)
    {
        Assert.ThrowsAny<ArgumentException>(() => new IntegrationEventNameAttribute(name!));
    }

    [Fact]
    public void An_outbox_message_survives_JSON_serialisation()
    {
        var original = new OutboxMessage(
            Guid.NewGuid(), "communities.member-joined-community", "{\"a\":1}",
            new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc),
            EventVersion: 2, CommunityId: 42, CorrelationId: "abc-123");

        var json = JsonSerializer.Serialize(original, Web);
        var read = JsonSerializer.Deserialize<OutboxMessage>(json, Web)!;

        Assert.Equal(2, read.EventVersion);
        Assert.Equal(42, read.CommunityId);
        Assert.Equal("abc-123", read.CorrelationId);
        Assert.Equal(original.EventId, read.EventId);
        Assert.Equal(original.EventType, read.EventType);
        Assert.Equal(original.Payload, read.Payload);
        Assert.Equal(original.OccurredOn, read.OccurredOn);
    }

    [Fact]
    public void An_old_outbox_row_as_JSON_loads_with_the_defaults()
    {
        var id = Guid.NewGuid();
        var json = $$"""
            {"eventId":"{{id}}","eventType":"Old.Type","payload":"{}","occurredOn":"2026-01-02T03:04:05Z"}
            """;

        var read = JsonSerializer.Deserialize<OutboxMessage>(json, Web)!;

        Assert.Equal(1, read.EventVersion);
        Assert.Null(read.CommunityId);
        Assert.Null(read.CorrelationId);
        Assert.Equal(id, read.EventId);
        Assert.Equal("Old.Type", read.EventType);
        Assert.Equal("{}", read.Payload);
        Assert.Equal(new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc), read.OccurredOn.ToUniversalTime());
    }

    [Fact]
    public void An_old_outbox_row_with_attempts_and_an_error_keeps_them()
    {
        var json = $$"""
            {"eventId":"{{Guid.NewGuid()}}","eventType":"Old.Type","payload":"{}","occurredOn":"2026-01-02T03:04:05Z","attempts":3,"lastError":"timeout"}
            """;

        var read = JsonSerializer.Deserialize<OutboxMessage>(json, Web)!;
        var legacy = new OutboxMessage(read.EventId, "t", "{}", read.OccurredOn, 3, "timeout");

        Assert.Equal(3, read.Attempts);
        Assert.Equal("timeout", read.LastError);
        Assert.Equal(1, read.EventVersion);
        Assert.Equal(3, legacy.Attempts);
        Assert.Equal("timeout", legacy.LastError);
        Assert.Equal(1, legacy.EventVersion);
    }

    [Fact]
    public void Existing_ways_to_create_an_outbox_message_still_work_with_4_arguments()
    {
        var m = new OutboxMessage(Guid.NewGuid(), "t", "{}", DateTime.UtcNow);

        AssertDefaults(m);
    }

    [Fact]
    public void Existing_ways_to_create_an_outbox_message_still_work_with_5_arguments()
    {
        var m = new OutboxMessage(Guid.NewGuid(), "t", "{}", DateTime.UtcNow, 2);

        AssertDefaults(m);
        Assert.Equal(2, m.Attempts);
    }

    [Fact]
    public void Existing_ways_to_create_an_outbox_message_still_work_with_6_arguments()
    {
        var m = new OutboxMessage(Guid.NewGuid(), "t", "{}", DateTime.UtcNow, 2, "err");

        AssertDefaults(m);
        Assert.Equal("err", m.LastError);
    }

    [Fact]
    public void The_package_version_is_increased()
    {
        var version = typeof(OutboxMessage).Assembly.GetName().Version!;
        var informational = typeof(OutboxMessage).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        var minimum = new Version(1, 9, 0);
        Assert.True(new Version(version.Major, version.Minor, version.Build) >= minimum);
        Assert.NotNull(informational);
        Assert.True(Version.Parse(informational!.Split('+', '-')[0]) >= minimum);
    }

    private static void AssertDefaults(OutboxMessage m)
    {
        Assert.Equal(1, m.EventVersion);
        Assert.Null(m.CommunityId);
        Assert.Null(m.CorrelationId);
    }
}
