using TSQR.Common.Persistence;

namespace TSQR.Common.Persistence.Tests;

public class DapperUnitOfWorkTests
{
    private static async Task<(DapperUnitOfWork Uow, FakeConnectionFactory Factory)> BegunAsync(Exception? commitFailure = null)
    {
        var factory = new FakeConnectionFactory { CommitFailure = commitFailure };
        var uow = new DapperUnitOfWork(factory);
        await uow.BeginAsync();
        return (uow, factory);
    }

    [Fact]
    public async Task BeginAsync_OpensConnectionAndBeginsOneTransaction()
    {
        var (uow, factory) = await BegunAsync();

        var connection = Assert.Single(factory.Connections);
        var transaction = Assert.Single(connection.Transactions);
        Assert.Same(connection, uow.Connection);
        Assert.Same(transaction, uow.Transaction);
    }

    [Fact]
    public async Task BeginAsync_WhileTransactionActive_ThrowsInvalidOperationException()
    {
        var (uow, _) = await BegunAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => uow.BeginAsync());
    }

    [Fact]
    public async Task CommitAsync_CommitsOnceAndDisposesTransactionAndConnection()
    {
        var (uow, factory) = await BegunAsync();

        await uow.CommitAsync();

        var connection = Assert.Single(factory.Connections);
        var transaction = Assert.Single(connection.Transactions);
        Assert.Equal(1, transaction.CommitCount);
        Assert.True(transaction.DisposeCount >= 1);
        Assert.True(connection.DisposeCount >= 1);
    }

    [Fact]
    public async Task CommitAsync_WithoutBegin_ThrowsInvalidOperationException()
    {
        var uow = new DapperUnitOfWork(new FakeConnectionFactory());

        await Assert.ThrowsAsync<InvalidOperationException>(() => uow.CommitAsync());
    }

    [Fact]
    public async Task CommitAsync_WhenCommitFails_RethrowsWithoutRetryOrNewTransaction()
    {
        var failure = new TestCommitException("commit rejected");
        var (uow, factory) = await BegunAsync(failure);

        var thrown = await Assert.ThrowsAsync<TestCommitException>(() => uow.CommitAsync());

        Assert.Same(failure, thrown);
        var connection = Assert.Single(factory.Connections);
        var transaction = Assert.Single(connection.Transactions);
        Assert.Equal(1, transaction.CommitCount);
    }

    [Fact]
    public async Task CommitAsync_WhenCommitFails_ReleasesTransactionAndConnection()
    {
        var (uow, factory) = await BegunAsync(new TestCommitException("commit rejected"));

        await Assert.ThrowsAsync<TestCommitException>(() => uow.CommitAsync());

        var connection = Assert.Single(factory.Connections);
        Assert.True(connection.DisposeCount >= 1);
        Assert.True(Assert.Single(connection.Transactions).DisposeCount >= 1);
        Assert.Throws<InvalidOperationException>(() => uow.Transaction);
    }

    [Fact]
    public async Task CommitAsync_AfterFailedCommit_ThrowsInvalidOperationException()
    {
        var (uow, factory) = await BegunAsync(new TestCommitException("commit rejected"));
        await Assert.ThrowsAsync<TestCommitException>(() => uow.CommitAsync());

        await Assert.ThrowsAsync<InvalidOperationException>(() => uow.CommitAsync());

        Assert.Equal(1, Assert.Single(Assert.Single(factory.Connections).Transactions).CommitCount);
    }

    [Fact]
    public async Task RollbackAsync_RollsBackAndReleasesConnection()
    {
        var (uow, factory) = await BegunAsync();

        await uow.RollbackAsync();

        var connection = Assert.Single(factory.Connections);
        var transaction = Assert.Single(connection.Transactions);
        Assert.Equal(1, transaction.RollbackCount);
        Assert.Equal(0, transaction.CommitCount);
        Assert.True(transaction.DisposeCount >= 1);
        Assert.True(connection.DisposeCount >= 1);
    }

    [Fact]
    public async Task RollbackAsync_WithoutBegin_DoesNothing()
    {
        var factory = new FakeConnectionFactory();
        var uow = new DapperUnitOfWork(factory);

        await uow.RollbackAsync();

        Assert.Empty(factory.Connections);
    }

    [Fact]
    public async Task DisposeAsync_WithUncommittedTransaction_DisposesTransactionAndConnection()
    {
        var (uow, factory) = await BegunAsync();

        await uow.DisposeAsync();

        var connection = Assert.Single(factory.Connections);
        var transaction = Assert.Single(connection.Transactions);
        Assert.Equal(0, transaction.CommitCount);
        Assert.True(transaction.DisposeCount >= 1);
        Assert.True(connection.DisposeCount >= 1);
    }

    [Fact]
    public async Task Dispose_WithUncommittedTransaction_DisposesTransactionAndConnection()
    {
        var (uow, factory) = await BegunAsync();

        uow.Dispose();

        var connection = Assert.Single(factory.Connections);
        var transaction = Assert.Single(connection.Transactions);
        Assert.Equal(0, transaction.CommitCount);
        Assert.True(transaction.DisposeCount >= 1);
        Assert.True(connection.DisposeCount >= 1);
    }

    [Fact]
    public void SessionConnectionAndTransaction_WithoutBegin_ThrowInvalidOperationException()
    {
        var uow = new DapperUnitOfWork(new FakeConnectionFactory());
        IDbSession session = uow;

        Assert.Throws<InvalidOperationException>(() => session.Connection);
        Assert.Throws<InvalidOperationException>(() => session.Transaction);
    }
}
