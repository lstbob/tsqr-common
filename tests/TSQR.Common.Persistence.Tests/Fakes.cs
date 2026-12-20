using System.Data;
using System.Data.Common;
using TSQR.Common.DomainKernel;
using TSQR.Common.Persistence;

namespace TSQR.Common.Persistence.Tests;

public sealed class TestCommitException(string message) : Exception(message);

public sealed class FakeDbTransaction(FakeDbConnection connection) : DbTransaction
{
    public int CommitCount { get; private set; }
    public int RollbackCount { get; private set; }
    public int DisposeCount { get; private set; }
    public Exception? CommitFailure { get; set; }

    public override IsolationLevel IsolationLevel => IsolationLevel.ReadCommitted;
    protected override DbConnection? DbConnection => connection;

    public override void Commit()
    {
        CommitCount++;
        if (CommitFailure is not null)
            throw CommitFailure;
    }

    public override void Rollback() => RollbackCount++;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            DisposeCount++;
        base.Dispose(disposing);
    }
}

public sealed class FakeDbConnection : DbConnection
{
    public int OpenCount { get; set; }
    public int DisposeCount { get; private set; }
    public List<FakeDbTransaction> Transactions { get; } = [];
    public Exception? CommitFailure { get; set; }

    [System.Diagnostics.CodeAnalysis.AllowNull]
    public override string ConnectionString { get; set; } = "";
    public override string Database => "fake";
    public override string DataSource => "fake";
    public override string ServerVersion => "1";
    public override ConnectionState State => ConnectionState.Open;

    public override void ChangeDatabase(string databaseName) { }
    public override void Close() { }
    public override void Open() { }

    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
    {
        var transaction = new FakeDbTransaction(this) { CommitFailure = CommitFailure };
        Transactions.Add(transaction);
        return transaction;
    }

    protected override DbCommand CreateDbCommand() => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            DisposeCount++;
        base.Dispose(disposing);
    }
}

public sealed class FakeConnectionFactory : IDbConnectionFactory
{
    public List<FakeDbConnection> Connections { get; } = [];
    public Exception? CommitFailure { get; set; }

    public Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        var connection = new FakeDbConnection { OpenCount = 1, CommitFailure = CommitFailure };
        Connections.Add(connection);
        return Task.FromResult<DbConnection>(connection);
    }
}

public sealed class StubSession : IDbSession
{
    public DbConnection Connection => throw new InvalidOperationException();
    public DbTransaction Transaction => throw new InvalidOperationException();
}

public sealed class PlainIdEntity(int id) : Entity<int>(id), IAggregateRoot;

public sealed class TypedIdEntity(WidgetId id) : Entity<WidgetId>(id), IAggregateRoot;

public sealed class WidgetId : ValueObject, IIntegerId
{
    public WidgetId(int value) => Value = value;
    public int Value { get; }
    protected override IEnumerable<object?> GetEqualityComponents() { yield return Value; }
}
