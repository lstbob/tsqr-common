using System.Data.Common;

namespace TSQR.Common.Persistence;

/// <summary>Opens database connections for the unit of work.</summary>
public interface IDbConnectionFactory
{
    Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default);
}
