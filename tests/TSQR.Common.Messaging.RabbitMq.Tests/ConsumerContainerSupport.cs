using Npgsql;
using TSQR.Common.Messaging;

namespace TSQR.Common.Messaging.RabbitMq.Tests;

[IntegrationEventName("test.dup.v1")]
public sealed record DupEvent : IntegrationEvent;

[IntegrationEventName("test.fail.v1")]
public sealed record FailEvent : IntegrationEvent;

[IntegrationEventName("test.replay.v1")]
public sealed record ReplayEvent : IntegrationEvent;

[IntegrationEventName("test.topology.v1")]
public sealed record TopologyEvent : IntegrationEvent;

public sealed class PgSettings
{
    public PgSettings(string connectionString) => ConnectionString = connectionString;
    public string ConnectionString { get; }
}

public sealed class CallCounter
{
    private int _calls;
    public int Calls => Volatile.Read(ref _calls);
    public void Increment() => Interlocked.Increment(ref _calls);
}

public sealed class NpgsqlInboxUnitOfWork : IInboxUnitOfWork, IAsyncDisposable
{
    private readonly PgSettings _settings;
    private NpgsqlConnection? _connection;

    public NpgsqlInboxUnitOfWork(PgSettings settings) => _settings = settings;

    public NpgsqlTransaction? Transaction { get; private set; }
    public NpgsqlConnection Connection => _connection!;

    public async Task BeginAsync(CancellationToken cancellationToken = default)
    {
        _connection = new NpgsqlConnection(_settings.ConnectionString);
        await _connection.OpenAsync(cancellationToken);
        Transaction = await _connection.BeginTransactionAsync(cancellationToken);
    }

    public Task CommitAsync(CancellationToken cancellationToken = default) =>
        Transaction!.CommitAsync(cancellationToken);

    public Task RollbackAsync(CancellationToken cancellationToken = default) =>
        Transaction is null ? Task.CompletedTask : Transaction.RollbackAsync(CancellationToken.None);

    public async ValueTask DisposeAsync()
    {
        if (Transaction is not null)
        {
            await Transaction.DisposeAsync();
        }

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }
    }
}

public sealed class NpgsqlInboxStore : IInboxStore
{
    private readonly NpgsqlInboxUnitOfWork _unitOfWork;

    public NpgsqlInboxStore(NpgsqlInboxUnitOfWork unitOfWork) => _unitOfWork = unitOfWork;

    public async Task<bool> TryBeginAsync(Guid eventId, string consumer, CancellationToken cancellationToken = default)
    {
        await using var command = new NpgsqlCommand(
            "insert into integration_event_inbox (event_id, consumer) values (@e, @c) on conflict (event_id, consumer) do nothing",
            _unitOfWork.Connection,
            _unitOfWork.Transaction);
        command.Parameters.AddWithValue("e", eventId);
        command.Parameters.AddWithValue("c", consumer);
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }
}

public sealed class RecordingDbHandler<TEvent> : IIntegrationEventHandler<TEvent>
    where TEvent : class, IIntegrationEvent
{
    private readonly NpgsqlInboxUnitOfWork _unitOfWork;
    private readonly CallCounter _counter;

    public RecordingDbHandler(NpgsqlInboxUnitOfWork unitOfWork, CallCounter counter)
    {
        _unitOfWork = unitOfWork;
        _counter = counter;
    }

    public async Task HandleAsync(TEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        _counter.Increment();
        await using var command = new NpgsqlCommand(
            "insert into handled_events (event_id) values (@e)",
            _unitOfWork.Connection,
            _unitOfWork.Transaction);
        command.Parameters.AddWithValue("e", integrationEvent.EventId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

public sealed class AlwaysFailingHandler<TEvent> : IIntegrationEventHandler<TEvent>
    where TEvent : class, IIntegrationEvent
{
    private readonly CallCounter _counter;

    public AlwaysFailingHandler(CallCounter counter) => _counter = counter;

    public Task HandleAsync(TEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        _counter.Increment();
        throw new InvalidOperationException("always fails");
    }
}
