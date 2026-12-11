using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace TSQR.Common.Messaging.RabbitMq;

public sealed class IntegrationEventHandlerRegistry
{
    private readonly ConcurrentDictionary<string, Type> _types = new(StringComparer.Ordinal);

    public IReadOnlyCollection<string> EventNames => _types.Keys.ToArray();

    public bool TryGetEventType(string eventName, [NotNullWhen(true)] out Type? eventType) =>
        _types.TryGetValue(eventName, out eventType);

    internal void Add(string eventName, Type eventType)
    {
        var existing = _types.GetOrAdd(eventName, eventType);
        if (existing != eventType)
        {
            throw new InvalidOperationException(
                $"Integration event name '{eventName}' is already mapped to {existing.FullName}.");
        }
    }
}
