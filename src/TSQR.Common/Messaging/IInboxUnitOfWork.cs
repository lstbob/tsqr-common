namespace TSQR.Common.Messaging;

/// <summary>
/// Transaction that spans the inbox row and the writes of the event handlers.
/// </summary>
public interface IInboxUnitOfWork
{
    Task BeginAsync(CancellationToken cancellationToken = default);

    Task CommitAsync(CancellationToken cancellationToken = default);

    Task RollbackAsync(CancellationToken cancellationToken = default);
}
