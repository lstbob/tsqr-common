using System.Data.Common;
using TSQR.Common.Messaging;

namespace TSQR.Common.Persistence;

/// <summary>
/// Unit of work over one connection and one transaction. Commit runs exactly once;
/// a failure propagates and leaves no active transaction.
/// </summary>
public sealed class DapperUnitOfWork(IDbConnectionFactory connectionFactory)
    : IUnitOfWork, IInboxUnitOfWork, IDbSession, IAsyncDisposable, IDisposable
{
    private DbConnection? _connection;
    private DbTransaction? _transaction;

    public DbConnection Connection => _connection ?? throw NoTransaction();

    public DbTransaction Transaction => _transaction ?? throw NoTransaction();

    public async Task BeginAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction is not null)
            throw new InvalidOperationException("A transaction is already active.");

        var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        try
        {
            _transaction = await connection.BeginTransactionAsync(cancellationToken);
            _connection = connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        var transaction = _transaction ?? throw NoTransaction();
        try
        {
            await transaction.CommitAsync(cancellationToken);
        }
        finally
        {
            await ReleaseAsync();
        }
    }

    public async Task RollbackAsync(CancellationToken cancellationToken = default)
    {
        var transaction = _transaction;
        if (transaction is null)
            return;

        try
        {
            await transaction.RollbackAsync(cancellationToken);
        }
        finally
        {
            await ReleaseAsync();
        }
    }

    public async ValueTask DisposeAsync() => await ReleaseAsync();

    public void Dispose()
    {
        var transaction = _transaction;
        var connection = _connection;
        _transaction = null;
        _connection = null;
        transaction?.Dispose();
        connection?.Dispose();
    }

    private async ValueTask ReleaseAsync()
    {
        var transaction = _transaction;
        var connection = _connection;
        _transaction = null;
        _connection = null;
        try
        {
            if (transaction is not null)
                await transaction.DisposeAsync();
        }
        finally
        {
            if (connection is not null)
                await connection.DisposeAsync();
        }
    }

    private static InvalidOperationException NoTransaction() => new("No transaction is active.");
}
