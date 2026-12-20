using System.Data.Common;
using Npgsql;

namespace TSQR.Common.Persistence;

/// <summary>Opens PostgreSQL connections from a data source and disposes it with the factory.</summary>
public sealed class NpgsqlConnectionFactory(NpgsqlDataSource dataSource) : IDbConnectionFactory, IAsyncDisposable, IDisposable
{
    public async Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default) =>
        await dataSource.OpenConnectionAsync(cancellationToken);

    public void Dispose() => dataSource.Dispose();

    public ValueTask DisposeAsync() => dataSource.DisposeAsync();
}
