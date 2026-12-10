using System.Collections.Concurrent;
using System.Reflection;

namespace TSQR.Common.Messaging;

public static class IntegrationEventNames
{
    private static readonly ConcurrentDictionary<Type, string> Cache = new();

    public static string For(Type eventType)
    {
        ArgumentNullException.ThrowIfNull(eventType);

        return Cache.GetOrAdd(
            eventType,
            static type => type.GetCustomAttribute<IntegrationEventNameAttribute>(inherit: false)?.Name
                ?? type.FullName
                ?? type.Name);
    }

    public static string For<TEvent>() where TEvent : IIntegrationEvent => For(typeof(TEvent));
}
