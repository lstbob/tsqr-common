using TSQR.Common.Exceptions;

namespace TSQR.Common.Persistence;

/// <summary>Thrown when an update or delete matched no row with the expected id and row version.</summary>
public sealed class ConcurrencyConflictException(string entityName, string entityId)
    : Exception($"The {entityName} '{entityId}' was changed or deleted by another writer."), IConcurrencyConflictException
{
    public string EntityName { get; } = entityName;

    public string EntityId { get; } = entityId;
}
