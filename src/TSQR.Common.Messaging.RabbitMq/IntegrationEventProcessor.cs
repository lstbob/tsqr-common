using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace TSQR.Common.Messaging.RabbitMq;

public sealed class IntegrationEventProcessor
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly ConcurrentDictionary<Type, Func<IServiceProvider, object, CancellationToken, Task>> Invokers = new();

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IntegrationEventHandlerRegistry _registry;
    private readonly IntegrationEventConsumerOptions _options;
    private readonly ILogger<IntegrationEventProcessor> _logger;

    public IntegrationEventProcessor(
        IServiceScopeFactory scopeFactory,
        IntegrationEventHandlerRegistry registry,
        IOptions<IntegrationEventConsumerOptions> options,
        ILogger<IntegrationEventProcessor> logger)
    {
        _scopeFactory = scopeFactory;
        _registry = registry;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<IntegrationEventConsumeOutcome> ProcessAsync(
        IncomingIntegrationEvent message,
        CancellationToken cancellationToken)
    {
        if (!TryRead(message, out var eventId, out var eventType, out var payload))
        {
            return IntegrationEventConsumeOutcome.DeadLetter;
        }

        await using var scope = _scopeFactory.CreateAsyncScope();
        IInboxUnitOfWork? unitOfWork = null;
        try
        {
            unitOfWork = scope.ServiceProvider.GetRequiredService<IInboxUnitOfWork>();
            var inbox = scope.ServiceProvider.GetRequiredService<IInboxStore>();
            await unitOfWork.BeginAsync(cancellationToken);
            if (!await inbox.TryBeginAsync(eventId, _options.ServiceName, cancellationToken))
            {
                await unitOfWork.RollbackAsync(cancellationToken);
                return IntegrationEventConsumeOutcome.Ack;
            }

            await Invokers.GetOrAdd(eventType, CreateInvoker)(scope.ServiceProvider, payload, cancellationToken);
            await unitOfWork.CommitAsync(cancellationToken);
            return IntegrationEventConsumeOutcome.Ack;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Handling integration event {EventId} of type {EventType} failed.", eventId, message.EventType);
            if (unitOfWork is not null)
            {
                try
                {
                    await unitOfWork.RollbackAsync(CancellationToken.None);
                }
                catch (Exception rollbackError)
                {
                    _logger.LogError(rollbackError, "Rolling back integration event {EventId} failed.", eventId);
                }
            }

            return IntegrationEventConsumeOutcome.Retry;
        }
    }

    private bool TryRead(IncomingIntegrationEvent message, out Guid eventId, out Type eventType, out object payload)
    {
        eventId = default;
        eventType = null!;
        payload = null!;
        if (!Guid.TryParse(message.MessageId, out eventId)
            || message.EventType is null
            || !_registry.TryGetEventType(message.EventType, out var type))
        {
            return false;
        }

        try
        {
            var value = JsonSerializer.Deserialize(message.Body.Span, type, JsonOptions);
            if (value is null)
            {
                return false;
            }

            eventType = type;
            payload = value;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static Func<IServiceProvider, object, CancellationToken, Task> CreateInvoker(Type eventType) =>
        (Func<IServiceProvider, object, CancellationToken, Task>)typeof(IntegrationEventProcessor)
            .GetMethod(nameof(CreateTypedInvoker), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
            .MakeGenericMethod(eventType)
            .Invoke(null, null)!;

    private static Func<IServiceProvider, object, CancellationToken, Task> CreateTypedInvoker<TEvent>()
        where TEvent : class, IIntegrationEvent =>
        async (services, payload, ct) =>
        {
            foreach (var handler in services.GetServices<IIntegrationEventHandler<TEvent>>())
            {
                await handler.HandleAsync((TEvent)payload, ct);
            }
        };
}
