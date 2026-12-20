using System.Globalization;
using Dapper;
using TSQR.Common.DomainKernel;

namespace TSQR.Common.Persistence;

/// <summary>
/// Generic PostgreSQL repository with optimistic concurrency on the <c>xmin</c> system column.
/// The result column aliases <c>Id</c> and <c>RowVersion</c> are reserved. Table, id and column
/// names are raw SQL identifiers and must come from trusted code.
/// </summary>
public abstract class SqlRepository<TEntity, TId>(IDbSession session)
    where TEntity : Entity<TId>, IAggregateRoot
    where TId : notnull
{
    private const string RowVersionSql = "xmin::text::bigint";

    protected IDbSession Session { get; } = session;

    protected abstract string TableName { get; }

    protected virtual string IdColumn => "id";

    /// <summary>The non-id columns, keyed by raw column identifier.</summary>
    protected abstract IReadOnlyDictionary<string, object?> GetColumnValues(TEntity entity);

    /// <summary>Builds the entity from a row keyed by result column name.</summary>
    protected abstract TEntity Map(IReadOnlyDictionary<string, object?> row);

    protected virtual object ToIdParameter(TId id) => id is IIntegerId integerId ? integerId.Value : id;

    protected virtual TId FromIdValue(object value) =>
        value is TId typed ? typed : (TId)Convert.ChangeType(value, typeof(TId), CultureInfo.InvariantCulture);

    public async Task AddAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        var columns = GetColumnValues(entity);
        var parameters = new DynamicParameters();
        var names = new List<string>();
        var index = 0;
        foreach (var value in columns.Values)
        {
            var name = $"p{index++}";
            names.Add("@" + name);
            parameters.Add(name, value);
        }

        var target = columns.Count == 0
            ? "DEFAULT VALUES"
            : $"({string.Join(", ", columns.Keys)}) VALUES ({string.Join(", ", names)})";
        var sql = $"INSERT INTO {TableName} {target} " +
                  $"RETURNING {IdColumn} AS \"Id\", {RowVersionSql} AS \"RowVersion\"";
        var row = (IDictionary<string, object>)await Session.Connection.QuerySingleAsync<dynamic>(
            new CommandDefinition(sql, parameters, Session.Transaction, cancellationToken: cancellationToken));

        entity.SetAssignedId(FromIdValue(row["Id"]));
        entity.SetRowVersion(Convert.ToInt64(row["RowVersion"], CultureInfo.InvariantCulture));
    }

    public async Task<TEntity?> GetByIdAsync(TId id, CancellationToken cancellationToken = default)
    {
        var sql = $"SELECT *, {RowVersionSql} AS \"RowVersion\" FROM {TableName} WHERE {IdColumn} = @Id";
        var parameters = new DynamicParameters();
        parameters.Add("Id", ToIdParameter(id));
        var found = await Session.Connection.QuerySingleOrDefaultAsync<dynamic>(
            new CommandDefinition(sql, parameters, Session.Transaction, cancellationToken: cancellationToken));
        if (found is null)
            return null;

        var row = new Dictionary<string, object?>((IDictionary<string, object?>)found);
        var entity = Map(row);
        entity.SetRowVersion(Convert.ToInt64(row["RowVersion"], CultureInfo.InvariantCulture));
        return entity;
    }

    public async Task UpdateAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        var columns = GetColumnValues(entity);
        var parameters = IdAndVersion(entity);
        var assignments = new List<string>();
        var index = 0;
        foreach (var (column, value) in columns)
        {
            var name = $"p{index++}";
            assignments.Add($"{column} = @{name}");
            parameters.Add(name, value);
        }

        var sql = assignments.Count == 0
            ? $"SELECT {RowVersionSql} AS \"RowVersion\" FROM {TableName} WHERE {IdColumn} = @Id AND {RowVersionSql} = @RowVersion"
            : $"UPDATE {TableName} SET {string.Join(", ", assignments)} " +
              $"WHERE {IdColumn} = @Id AND {RowVersionSql} = @RowVersion RETURNING {RowVersionSql} AS \"RowVersion\"";
        var newVersion = await Session.Connection.QuerySingleOrDefaultAsync<long?>(
            new CommandDefinition(sql, parameters, Session.Transaction, cancellationToken: cancellationToken));
        if (newVersion is null)
            throw Conflict(entity);

        entity.SetRowVersion(newVersion.Value);
    }

    public async Task DeleteAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        var sql = $"DELETE FROM {TableName} WHERE {IdColumn} = @Id AND {RowVersionSql} = @RowVersion";
        var affected = await Session.Connection.ExecuteAsync(
            new CommandDefinition(sql, IdAndVersion(entity), Session.Transaction, cancellationToken: cancellationToken));
        if (affected == 0)
            throw Conflict(entity);
    }

    private DynamicParameters IdAndVersion(TEntity entity)
    {
        var parameters = new DynamicParameters();
        parameters.Add("Id", ToIdParameter(entity.Id));
        parameters.Add("RowVersion", entity.RowVersion);
        return parameters;
    }

    private ConcurrencyConflictException Conflict(TEntity entity) =>
        new(typeof(TEntity).Name, Convert.ToString(ToIdParameter(entity.Id), CultureInfo.InvariantCulture) ?? string.Empty);
}
