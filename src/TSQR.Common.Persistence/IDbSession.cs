using System.Data.Common;

namespace TSQR.Common.Persistence;

/// <summary>The connection and transaction of the active unit of work.</summary>
public interface IDbSession
{
    /// <exception cref="InvalidOperationException">No transaction is active.</exception>
    DbConnection Connection { get; }

    /// <exception cref="InvalidOperationException">No transaction is active.</exception>
    DbTransaction Transaction { get; }
}
