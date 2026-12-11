using TSQR.Common.Messaging;

namespace TSQR.Common.Messaging.RabbitMq.Tests;

public sealed class RecordingUnitOfWork : IInboxUnitOfWork
{
    private readonly ConsumerProbe _probe;
    public RecordingUnitOfWork(ConsumerProbe probe) => _probe = probe;

    public Task BeginAsync(CancellationToken cancellationToken = default)
    {
        _probe.Log.Enqueue("begin");
        return Task.CompletedTask;
    }

    public Task CommitAsync(CancellationToken cancellationToken = default)
    {
        if (_probe.CommitFailure is not null)
        {
            throw _probe.CommitFailure;
        }

        _probe.Log.Enqueue("commit");
        return Task.CompletedTask;
    }

    public Task RollbackAsync(CancellationToken cancellationToken = default)
    {
        _probe.Log.Enqueue("rollback");
        return Task.CompletedTask;
    }
}

public sealed class InMemoryInboxStore : IInboxStore
{
    private readonly ConsumerProbe _probe;
    public InMemoryInboxStore(ConsumerProbe probe) => _probe = probe;

    public Task<bool> TryBeginAsync(Guid eventId, string consumer, CancellationToken cancellationToken = default)
    {
        _probe.Log.Enqueue($"tryBegin:{eventId}:{consumer}");
        return Task.FromResult(_probe.Processed.Add($"{eventId}:{consumer}"));
    }
}
