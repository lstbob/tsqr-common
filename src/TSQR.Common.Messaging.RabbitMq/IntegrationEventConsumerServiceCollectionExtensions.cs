using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace TSQR.Common.Messaging.RabbitMq;

public static class IntegrationEventConsumerServiceCollectionExtensions
{
    public static IServiceCollection AddTsqrIntegrationEventConsumer(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddRabbitMqOptions(configuration);
        services.AddOptions<IntegrationEventConsumerOptions>()
            .Configure(o =>
            {
                var section = configuration.GetSection(IntegrationEventConsumerOptions.SectionName);
                o.ServiceName = section[nameof(o.ServiceName)] ?? string.Empty;
                o.DeliveryLimit = ReadInt(section, nameof(o.DeliveryLimit), o.DeliveryLimit);
                o.PrefetchCount = ReadInt(section, nameof(o.PrefetchCount), o.PrefetchCount);
            })
            .Validate(o => !string.IsNullOrWhiteSpace(o.ServiceName), "RabbitMq:Consumer:ServiceName is required.")
            .Validate(o => o.DeliveryLimit >= 1, "RabbitMq:Consumer:DeliveryLimit must be at least 1.")
            .Validate(o => o.PrefetchCount >= 1, "RabbitMq:Consumer:PrefetchCount must be at least 1.");

        services.GetOrAddRegistry();
        services.TryAddSingleton<IntegrationEventProcessor>();
        services.AddHostedService<IntegrationEventConsumerService>();
        return services;
    }

    public static IServiceCollection AddIntegrationEventHandler<TEvent, THandler>(this IServiceCollection services)
        where TEvent : class, IIntegrationEvent
        where THandler : class, IIntegrationEventHandler<TEvent>
    {
        services.GetOrAddRegistry().Add(IntegrationEventNames.For<TEvent>(), typeof(TEvent));
        services.TryAddEnumerable(
            ServiceDescriptor.Scoped<IIntegrationEventHandler<TEvent>, THandler>());
        return services;
    }

    private static int ReadInt(IConfiguration section, string key, int fallback) =>
        string.IsNullOrWhiteSpace(section[key]) ? fallback : int.TryParse(section[key], out var value) ? value : 0;

    private static IntegrationEventHandlerRegistry GetOrAddRegistry(this IServiceCollection services)
    {
        var existing = services
            .FirstOrDefault(d => d.ServiceType == typeof(IntegrationEventHandlerRegistry))
            ?.ImplementationInstance as IntegrationEventHandlerRegistry;
        if (existing is not null)
        {
            return existing;
        }

        var registry = new IntegrationEventHandlerRegistry();
        services.AddSingleton(registry);
        return registry;
    }
}
