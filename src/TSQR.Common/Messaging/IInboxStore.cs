namespace TSQR.Common.Messaging;

/// <summary>
/// Idempotent Receiver store. An implementation must write the inbox row on the
/// same transaction that <see cref="IInboxUnitOfWork"/> controls.
/// </summary>
public interface IInboxStore
{
    /// <summary>
    /// Records the event for the consumer. Returns <c>false</c> when the consumer
    /// already processed the event.
    /// </summary>
    Task<bool> TryBeginAsync(Guid eventId, string consumer, CancellationToken cancellationToken = default);
}
