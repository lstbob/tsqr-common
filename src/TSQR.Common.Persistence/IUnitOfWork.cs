namespace TSQR.Common.Persistence;

/// <summary>A single database transaction. A failed commit is final and is never retried.</summary>
public interface IUnitOfWork
{
    Task BeginAsync(CancellationToken cancellationToken = default);

    Task CommitAsync(CancellationToken cancellationToken = default);

    Task RollbackAsync(CancellationToken cancellationToken = default);
}
