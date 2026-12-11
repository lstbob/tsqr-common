using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace TSQR.Common.Messaging.RabbitMq;

public static class RabbitMqServiceCollectionExtensions
{
    public static IServiceCollection AddTsqrRabbitMqTransport(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddRabbitMqOptions(configuration);
        services.TryAddSingleton<RabbitMqPublishChannel>();
        services.AddSingleton<IRabbitMqPublishChannel>(sp => sp.GetRequiredService<RabbitMqPublishChannel>());
        services.AddSingleton<IIntegrationEventTransport, RabbitMqIntegrationEventTransport>();
        services.AddHostedService<RabbitMqExchangeInitializer>();
        return services;
    }

    internal static void AddRabbitMqOptions(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RabbitMqOptions>()
            .Bind(configuration.GetSection(RabbitMqOptions.SectionName))
            .Validate(o => !string.IsNullOrWhiteSpace(o.Host), "RabbitMq:Host is required.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.User), "RabbitMq:User is required.")
            .Validate(o => !string.IsNullOrEmpty(o.Password), "RabbitMq:Password is required.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.VirtualHost), "RabbitMq:VirtualHost is required.");
    }
}
