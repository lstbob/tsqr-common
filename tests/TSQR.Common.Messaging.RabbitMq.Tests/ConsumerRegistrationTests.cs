using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using TSQR.Common.Messaging;

namespace TSQR.Common.Messaging.RabbitMq.Tests;

public class ConsumerRegistrationTests
{
    [Fact]
    public void The_inbox_ports_live_in_the_shared_package()
    {
        var common = typeof(IIntegrationEvent).Assembly;

        Assert.Same(common, typeof(IInboxStore).Assembly);
        Assert.Same(common, typeof(IInboxUnitOfWork).Assembly);
        Assert.Equal("TSQR.Common.Messaging", typeof(IInboxStore).Namespace);
        Assert.Equal("TSQR.Common.Messaging", typeof(IInboxUnitOfWork).Namespace);

        var tryBegin = typeof(IInboxStore).GetMethod("TryBeginAsync");
        Assert.NotNull(tryBegin);
        Assert.Equal(typeof(Task<bool>), tryBegin!.ReturnType);
        Assert.Equal(
            new[] { typeof(Guid), typeof(string), typeof(CancellationToken) },
            tryBegin.GetParameters().Select(p => p.ParameterType));
        Assert.True(tryBegin.GetParameters()[2].HasDefaultValue);

        foreach (var name in new[] { "BeginAsync", "CommitAsync", "RollbackAsync" })
        {
            var method = typeof(IInboxUnitOfWork).GetMethod(name);
            Assert.NotNull(method);
            Assert.Equal(typeof(Task), method!.ReturnType);
        }

        Assert.DoesNotContain(
            common.GetReferencedAssemblies(),
            a => a.Name == "RabbitMQ.Client");
    }

    [Fact]
    public void The_handler_is_mapped_from_the_stable_event_name()
    {
        var services = new ServiceCollection();
        services.AddIntegrationEventHandler<ToolLoaned, ProbeHandlerA>();
        using var provider = services.BuildServiceProvider();

        var registry = provider.GetRequiredService<IntegrationEventHandlerRegistry>();

        Assert.True(registry.TryGetEventType("tool.loaned.v1", out var type));
        Assert.Equal(typeof(ToolLoaned), type);
        Assert.Contains("tool.loaned.v1", registry.EventNames);
    }

    [Fact]
    public void The_clr_full_name_is_used_when_the_event_has_no_name_attribute()
    {
        var services = new ServiceCollection();
        services.AddIntegrationEventHandler<UnnamedEvent, UnnamedHandler>();
        using var provider = services.BuildServiceProvider();

        var registry = provider.GetRequiredService<IntegrationEventHandlerRegistry>();

        Assert.True(registry.TryGetEventType(typeof(UnnamedEvent).FullName!, out var type));
        Assert.Equal(typeof(UnnamedEvent), type);
    }

    [Fact]
    public void The_handler_is_resolved_as_a_scoped_handler()
    {
        var services = new ServiceCollection();
        services.AddIntegrationEventHandler<ToolLoaned, ProbeHandlerA>();

        var descriptor = Assert.Single(
            services,
            d => d.ServiceType == typeof(IIntegrationEventHandler<ToolLoaned>));
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
        Assert.Equal(typeof(ProbeHandlerA), descriptor.ImplementationType);
    }

    [Fact]
    public void Registering_the_same_handler_twice_adds_it_once()
    {
        var services = new ServiceCollection();
        services.AddIntegrationEventHandler<ToolLoaned, ProbeHandlerA>();
        services.AddIntegrationEventHandler<ToolLoaned, ProbeHandlerA>();

        Assert.Single(
            services,
            d => d.ServiceType == typeof(IIntegrationEventHandler<ToolLoaned>));
    }

    [Fact]
    public void Two_event_types_with_the_same_name_are_rejected()
    {
        var services = new ServiceCollection();
        services.AddIntegrationEventHandler<ToolLoaned, ProbeHandlerA>();

        Assert.Throws<InvalidOperationException>(
            () => services.AddIntegrationEventHandler<OtherToolLoaned, OtherHandler>());
    }

    [Fact]
    public void Handlers_registered_before_the_consumer_are_kept()
    {
        var services = new ServiceCollection();
        services.AddIntegrationEventHandler<ToolLoaned, ProbeHandlerA>();
        services.AddTsqrIntegrationEventConsumer(ConsumerTestConfig.Config());
        services.AddIntegrationEventHandler<ToolReturned, ReturnedHandler>();
        using var provider = services.BuildServiceProvider();

        var registry = provider.GetRequiredService<IntegrationEventHandlerRegistry>();

        Assert.Contains("tool.loaned.v1", registry.EventNames);
        Assert.Contains("tool.returned.v1", registry.EventNames);
    }

    [Fact]
    public void The_consumer_options_are_bound_with_defaults()
    {
        var services = new ServiceCollection();
        services.AddTsqrIntegrationEventConsumer(ConsumerTestConfig.Config(host: "broker", port: "5673"));
        using var provider = services.BuildServiceProvider();

        var consumer = provider.GetRequiredService<IOptions<IntegrationEventConsumerOptions>>().Value;
        var connection = provider.GetRequiredService<IOptions<RabbitMqOptions>>().Value;

        Assert.Equal("support", consumer.ServiceName);
        Assert.Equal(5, consumer.DeliveryLimit);
        Assert.Equal(10, consumer.PrefetchCount);
        Assert.Equal("broker", connection.Host);
        Assert.Equal(5673, connection.Port);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_service_name_fails_validation(string? serviceName)
    {
        var services = new ServiceCollection();
        services.AddTsqrIntegrationEventConsumer(ConsumerTestConfig.Config(serviceName: serviceName));
        using var provider = services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<IntegrationEventConsumerOptions>>().Value);
    }

    [Fact]
    public void A_delivery_limit_below_one_fails_validation()
    {
        var services = new ServiceCollection();
        services.AddTsqrIntegrationEventConsumer(ConsumerTestConfig.Config(deliveryLimit: "0"));
        using var provider = services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<IntegrationEventConsumerOptions>>().Value);
    }

    [Fact]
    public void A_prefetch_count_below_one_fails_validation()
    {
        var services = new ServiceCollection();
        services.AddTsqrIntegrationEventConsumer(ConsumerTestConfig.Config(prefetchCount: "0"));
        using var provider = services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<IntegrationEventConsumerOptions>>().Value);
    }

    [Fact]
    public void The_consumer_hosted_service_is_registered()
    {
        var services = new ServiceCollection();
        services.AddTsqrIntegrationEventConsumer(ConsumerTestConfig.Config());

        Assert.Contains(
            services,
            d => d.ServiceType == typeof(IHostedService)
                && d.ImplementationType == typeof(IntegrationEventConsumerService));
    }
}

public sealed class UnnamedHandler : IIntegrationEventHandler<UnnamedEvent>
{
    public Task HandleAsync(UnnamedEvent integrationEvent, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}

public sealed class OtherHandler : IIntegrationEventHandler<OtherToolLoaned>
{
    public Task HandleAsync(OtherToolLoaned integrationEvent, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
