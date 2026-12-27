using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;

namespace TSQR.Common.Messaging.RabbitMq;

public sealed class IntegrationEventConsumerService : BackgroundService
{
    private readonly RabbitMqOptions _rabbit;
    private readonly IntegrationEventConsumerOptions _options;
    private readonly IntegrationEventConsumerTopology _topology;
    private readonly IntegrationEventProcessor _processor;
    private IConnection? _connection;
    private IChannel? _channel;
    private string? _consumerTag;

    public IntegrationEventConsumerService(
        IOptions<RabbitMqOptions> rabbit,
        IOptions<IntegrationEventConsumerOptions> options,
        IntegrationEventHandlerRegistry registry,
        IntegrationEventProcessor processor)
    {
        _rabbit = rabbit.Value;
        _options = options.Value;
        _topology = IntegrationEventConsumerTopology.Create(_options, registry);
        _processor = processor;
    }

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _rabbit.Host,
            Port = _rabbit.Port,
            UserName = _rabbit.User,
            Password = _rabbit.Password,
            VirtualHost = _rabbit.VirtualHost,
            ClientProvidedName = $"{_options.ServiceName}.integration-events-consumer",
        };
        _connection = await factory.CreateConnectionAsync(cancellationToken);
        var channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);
        _channel = channel;

        if (_rabbit.DeclareTopology)
        {
            await DeclareTopologyAsync(channel, cancellationToken);
        }
        else
        {
            await RequireTopologyAsync(channel, cancellationToken);
        }

        await channel.BasicQosAsync(0, (ushort)_options.PrefetchCount, false, cancellationToken);
        await base.StartAsync(cancellationToken);
    }

    private async Task DeclareTopologyAsync(IChannel channel, CancellationToken cancellationToken)
    {
        await channel.ExchangeDeclareAsync(
            RabbitMqIntegrationEventTransport.ExchangeName, ExchangeType.Topic, true, false,
            cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(
            _topology.DeadLetterExchangeName, ExchangeType.Fanout, true, false,
            cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(
            _topology.DeadLetterQueueName, true, false, false,
            new Dictionary<string, object?> { ["x-queue-type"] = "quorum" },
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(
            _topology.DeadLetterQueueName, _topology.DeadLetterExchangeName, string.Empty,
            cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(
            _topology.QueueName, true, false, false, new Dictionary<string, object?>(_topology.QueueArguments),
            cancellationToken: cancellationToken);
        foreach (var key in _topology.RoutingKeys)
        {
            await channel.QueueBindAsync(
                _topology.QueueName, RabbitMqIntegrationEventTransport.ExchangeName, key,
                cancellationToken: cancellationToken);
        }
    }

    private async Task RequireTopologyAsync(IChannel channel, CancellationToken cancellationToken)
    {
        await ExistingTopology.RequireExchangeAsync(
            channel, RabbitMqIntegrationEventTransport.ExchangeName, cancellationToken);
        await ExistingTopology.RequireExchangeAsync(channel, _topology.DeadLetterExchangeName, cancellationToken);
        await ExistingTopology.RequireQueueAsync(channel, _topology.DeadLetterQueueName, cancellationToken);
        await ExistingTopology.RequireQueueAsync(channel, _topology.QueueName, cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var channel = _channel!;
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, args) =>
        {
            var message = new IncomingIntegrationEvent(
                args.BasicProperties.MessageId,
                args.BasicProperties.Type,
                args.Body);
            var outcome = await _processor.ProcessAsync(message, stoppingToken);
            switch (outcome)
            {
                case IntegrationEventConsumeOutcome.Ack:
                    await channel.BasicAckAsync(args.DeliveryTag, false, CancellationToken.None);
                    break;
                case IntegrationEventConsumeOutcome.Retry:
                    await channel.BasicNackAsync(args.DeliveryTag, false, true, CancellationToken.None);
                    break;
                default:
                    await channel.BasicNackAsync(args.DeliveryTag, false, false, CancellationToken.None);
                    break;
            }
        };

        _consumerTag = await channel.BasicConsumeAsync(_topology.QueueName, false, consumer, stoppingToken);
        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        await CloseAsync();
    }

    public override void Dispose()
    {
        CloseAsync().GetAwaiter().GetResult();
        base.Dispose();
    }

    private async Task CloseAsync()
    {
        var channel = Interlocked.Exchange(ref _channel, null);
        var connection = Interlocked.Exchange(ref _connection, null);
        try
        {
            if (channel is not null)
            {
                if (_consumerTag is not null && channel.IsOpen)
                {
                    await channel.BasicCancelAsync(_consumerTag);
                }

                await channel.DisposeAsync();
            }
        }
        catch (Exception ex) when (ex is AlreadyClosedException or OperationCanceledException)
        {
        }

        if (connection is not null)
        {
            await connection.DisposeAsync();
        }
    }
}
