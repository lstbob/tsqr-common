using Npgsql;
using Testcontainers.PostgreSql;
using TSQR.Common.DomainKernel;
using TSQR.Common.Persistence;

namespace TSQR.Common.Persistence.Tests;

public sealed class Widget : Entity<WidgetId>, IAggregateRoot
{
    public Widget(WidgetId id, string name, string? code = null) : base(id)
    {
        Name = name;
        Code = code;
    }

    public string Name { get; private set; }
    public string? Code { get; }

    public void Rename(string name) => Name = name;
}

public sealed class WidgetRepository(IDbSession session) : SqlRepository<Widget, WidgetId>(session)
{
    protected override string TableName => "widgets";
    protected override string IdColumn => "\"WidgetId\"";

    protected override IReadOnlyDictionary<string, object?> GetColumnValues(Widget entity) =>
        new Dictionary<string, object?> { ["name"] = entity.Name, ["code"] = entity.Code };

    protected override Widget Map(IReadOnlyDictionary<string, object?> row) =>
        new(new WidgetId(Convert.ToInt32(row["WidgetId"])), (string)row["name"]!, row["code"] as string);

    protected override object ToIdParameter(WidgetId id) => id.Value;
    protected override WidgetId FromIdValue(object value) => new(Convert.ToInt32(value));
}

public sealed class PersistenceFixture : IAsyncLifetime
{
    public PostgreSqlContainer Postgres { get; } = new PostgreSqlBuilder("postgres:16").Build();
    public NpgsqlDataSource DataSource { get; private set; } = null!;
    public IDbConnectionFactory Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await Postgres.StartAsync();
        DataSource = NpgsqlDataSource.Create(Postgres.GetConnectionString());
        Factory = new NpgsqlConnectionFactory(DataSource);
        await using var command = DataSource.CreateCommand(
            "create table widgets (\"WidgetId\" integer generated always as identity primary key, " +
            "name text not null, code text, " +
            "constraint widgets_code_key unique (code) deferrable initially deferred)");
        await command.ExecuteNonQueryAsync();
    }

    public async Task DisposeAsync()
    {
        await DataSource.DisposeAsync();
        await Postgres.DisposeAsync();
    }
}

public class PersistenceIntegrationTests(PersistenceFixture fixture) : IClassFixture<PersistenceFixture>
{
    private async Task<(DapperUnitOfWork Uow, WidgetRepository Repo)> BeginAsync()
    {
        var uow = new DapperUnitOfWork(fixture.Factory);
        await uow.BeginAsync();
        return (uow, new WidgetRepository(uow));
    }

    private async Task<Widget> SeedAsync(string name, string? code = null)
    {
        var (uow, repo) = await BeginAsync();
        await using (uow)
        {
            var widget = new Widget(new WidgetId(0), name, code);
            await repo.AddAsync(widget);
            await uow.CommitAsync();
            return widget;
        }
    }

    private async Task<Widget> LoadAsync(WidgetId id)
    {
        var (uow, repo) = await BeginAsync();
        await using (uow)
        {
            var widget = await repo.GetByIdAsync(id);
            await uow.CommitAsync();
            return widget!;
        }
    }

    private async Task<(string? Name, long? Xmin)> RowAsync(int id)
    {
        await using var command = fixture.DataSource.CreateCommand(
            "select name, xmin::text::bigint from widgets where \"WidgetId\" = $1");
        command.Parameters.AddWithValue(id);
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? (reader.GetString(0), reader.GetInt64(1)) : (null, null);
    }

    private async Task<long> CountByCodeAsync(string code)
    {
        await using var command = fixture.DataSource.CreateCommand("select count(*) from widgets where code = $1");
        command.Parameters.AddWithValue(code);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    [Fact]
    public async Task AddAsync_WithQuotedIdColumnAndTypedId_AssignsIdAndRowVersion()
    {
        var widget = await SeedAsync("hammer");

        Assert.True(widget.Id.Value > 0);
        Assert.True(widget.RowVersion > 0);
        var loaded = await LoadAsync(widget.Id);
        Assert.Equal("hammer", loaded.Name);
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsCommittedEntityWithRowVersion()
    {
        var seeded = await SeedAsync("saw");

        var loaded = await LoadAsync(seeded.Id);

        Assert.Equal("saw", loaded.Name);
        var row = await RowAsync(seeded.Id.Value);
        Assert.Equal(row.Xmin, loaded.RowVersion);
    }

    [Fact]
    public async Task GetByIdAsync_MissingRow_ReturnsNull()
    {
        var (uow, repo) = await BeginAsync();
        await using (uow)
            Assert.Null(await repo.GetByIdAsync(new WidgetId(int.MaxValue)));
    }

    [Fact]
    public async Task UpdateAsync_WithCurrentRowVersion_UpdatesAndChangesRowVersion()
    {
        var seeded = await SeedAsync("saw");
        var widget = await LoadAsync(seeded.Id);
        var before = widget.RowVersion;

        var (uow, repo) = await BeginAsync();
        await using (uow)
        {
            widget.Rename("jigsaw");
            await repo.UpdateAsync(widget);
            await uow.CommitAsync();
        }

        Assert.NotEqual(before, widget.RowVersion);
        var row = await RowAsync(seeded.Id.Value);
        Assert.Equal("jigsaw", row.Name);
        Assert.Equal(row.Xmin, widget.RowVersion);
    }

    [Fact]
    public async Task UpdateAsync_WithStaleRowVersion_ThrowsConflictAndKeepsOtherWrite()
    {
        var seeded = await SeedAsync("saw");
        var first = await LoadAsync(seeded.Id);
        var second = await LoadAsync(seeded.Id);

        var (uow1, repo1) = await BeginAsync();
        await using (uow1)
        {
            first.Rename("bandsaw");
            await repo1.UpdateAsync(first);
            await uow1.CommitAsync();
        }

        var (uow2, repo2) = await BeginAsync();
        await using (uow2)
        {
            second.Rename("fretsaw");
            var ex = await Assert.ThrowsAsync<ConcurrencyConflictException>(() => repo2.UpdateAsync(second));
            Assert.Equal("Widget", ex.EntityName);
            Assert.Equal(seeded.Id.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), ex.EntityId);
            await uow2.RollbackAsync();
        }

        Assert.Equal("bandsaw", (await RowAsync(seeded.Id.Value)).Name);
    }

    [Fact]
    public async Task DeleteAsync_WithCurrentRowVersion_RemovesRow()
    {
        var seeded = await SeedAsync("chisel");
        var widget = await LoadAsync(seeded.Id);

        var (uow, repo) = await BeginAsync();
        await using (uow)
        {
            await repo.DeleteAsync(widget);
            await uow.CommitAsync();
        }

        Assert.Null((await RowAsync(seeded.Id.Value)).Name);
    }

    [Fact]
    public async Task DeleteAsync_WithStaleRowVersion_ThrowsConflictAndKeepsRow()
    {
        var seeded = await SeedAsync("drill");
        var first = await LoadAsync(seeded.Id);
        var second = await LoadAsync(seeded.Id);

        var (uow1, repo1) = await BeginAsync();
        await using (uow1)
        {
            first.Rename("hammer drill");
            await repo1.UpdateAsync(first);
            await uow1.CommitAsync();
        }

        var (uow2, repo2) = await BeginAsync();
        await using (uow2)
        {
            var ex = await Assert.ThrowsAsync<ConcurrencyConflictException>(() => repo2.DeleteAsync(second));
            Assert.Equal("Widget", ex.EntityName);
            Assert.Equal(seeded.Id.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), ex.EntityId);
            await uow2.RollbackAsync();
        }

        Assert.Equal("hammer drill", (await RowAsync(seeded.Id.Value)).Name);
    }

    [Theory]
    [InlineData("update")]
    [InlineData("delete")]
    public async Task UpdateAndDelete_OfDeletedRow_ThrowConflict(string change)
    {
        var seeded = await SeedAsync("gone");
        var stale = await LoadAsync(seeded.Id);
        var other = await LoadAsync(seeded.Id);

        var (uow1, repo1) = await BeginAsync();
        await using (uow1)
        {
            await repo1.DeleteAsync(other);
            await uow1.CommitAsync();
        }

        var (uow2, repo2) = await BeginAsync();
        await using (uow2)
        {
            var ex = await Assert.ThrowsAsync<ConcurrencyConflictException>(() =>
                change == "update" ? repo2.UpdateAsync(stale) : repo2.DeleteAsync(stale));
            Assert.Equal("Widget", ex.EntityName);
            Assert.Equal(seeded.Id.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), ex.EntityId);
            await uow2.RollbackAsync();
        }
    }

    [Theory]
    [InlineData("rollback")]
    [InlineData("dispose")]
    public async Task RollbackOrDisposeWithoutCommit_PersistsNothing(string ending)
    {
        var code = "abandon-" + ending;
        var (uow, repo) = await BeginAsync();
        var widget = new Widget(new WidgetId(0), "temp", code);
        await repo.AddAsync(widget);

        if (ending == "rollback")
            await uow.RollbackAsync();
        await uow.DisposeAsync();

        Assert.Equal(0, await CountByCodeAsync(code));
    }

    [Fact]
    public async Task CommitAsync_WhenCommitFails_ThrowsAndDoesNotRetry()
    {
        const string code = "duplicate-code";
        var (uow, repo) = await BeginAsync();
        await using (uow)
        {
            await repo.AddAsync(new Widget(new WidgetId(0), "one", code));
            await repo.AddAsync(new Widget(new WidgetId(0), "two", code));

            await Assert.ThrowsAsync<PostgresException>(() => uow.CommitAsync());
            await Assert.ThrowsAsync<InvalidOperationException>(() => uow.CommitAsync());
        }

        Assert.Equal(0, await CountByCodeAsync(code));
    }

    [Fact]
    public async Task RepositoryMethods_WithCancelledToken_ThrowOperationCanceled()
    {
        var seeded = await SeedAsync("cancel-me");
        var widget = await LoadAsync(seeded.Id);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var token = cts.Token;

        var operations = new Func<WidgetRepository, Task>[]
        {
            repo => repo.AddAsync(new Widget(new WidgetId(0), "never"), token),
            repo => repo.GetByIdAsync(seeded.Id, token),
            repo => repo.UpdateAsync(widget, token),
            repo => repo.DeleteAsync(widget, token),
        };

        foreach (var operation in operations)
        {
            var (uow, repo) = await BeginAsync();
            await using (uow)
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation(repo));
        }

        Assert.Equal("cancel-me", (await RowAsync(seeded.Id.Value)).Name);
    }
}

public class DapperUnitOfWorkCancellationTests
{
    private sealed class TokenObservingFactory : IDbConnectionFactory
    {
        public CancellationToken Observed { get; private set; }

        public Task<System.Data.Common.DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            Observed = cancellationToken;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<System.Data.Common.DbConnection>(new FakeDbConnection());
        }
    }

    [Fact]
    public async Task BeginAsync_WithCancelledToken_PassesTokenToFactoryAndThrows()
    {
        var factory = new TokenObservingFactory();
        var uow = new DapperUnitOfWork(factory);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => uow.BeginAsync(cts.Token));

        Assert.Equal(cts.Token, factory.Observed);
        Assert.Throws<InvalidOperationException>(() => uow.Transaction);
    }
}
