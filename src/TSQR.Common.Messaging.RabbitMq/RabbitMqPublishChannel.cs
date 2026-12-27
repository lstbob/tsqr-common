using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace TSQR.Common.Messaging.RabbitMq;

public sealed class RabbitMqPublishChannel : IRabbitMqPublishChannel, IAsyncDisposable, IDisposable
{
    private readonly RabbitMqOptions _options;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    public RabbitMqPublishChannel(IOptions<RabbitMqOptions> options) => _options = options.Value;

    public async Task EnsureExchangeAsync(CancellationToken ct) => await GetChannelAsync(ct);

    public async Task<bool> TryPublishAsync(
        string exchange,
        string routingKey,
        BasicProperties properties,
        ReadOnlyMemory<byte> body,
        CancellationToken ct)
    {
        var channel = await GetChannelAsync(ct);
        try
        {
            await channel.BasicPublishAsync(exchange, routingKey, false, properties, body, ct);
            return true;
        }
        catch (PublishException)
        {
            return false;
        }
    }

    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null)
        {
            await _channel.DisposeAsync();
        }

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }

        _gate.Dispose();
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            if (_channel is { IsOpen: true })
            {
                return _channel;
            }

            if (_connection is not { IsOpen: true })
            {
                if (_connection is not null)
                {
                    await _connection.DisposeAsync();
                }

                var factory = new ConnectionFactory
                {
                    HostName = _options.Host,
                    Port = _options.Port,
                    UserName = _options.User,
                    Password = _options.Password,
                    VirtualHost = _options.VirtualHost,
                };
                _connection = await factory.CreateConnectionAsync(ct);
            }

            _channel = await _connection.CreateChannelAsync(
                new CreateChannelOptions(
                    publisherConfirmationsEnabled: true,
                    publisherConfirmationTrackingEnabled: true),
                ct);
            if (_options.DeclareTopology)
            {
                await _channel.ExchangeDeclareAsync(
                    RabbitMqIntegrationEventTransport.ExchangeName,
                    ExchangeType.Topic,
                    durable: true,
                    autoDelete: false,
                    cancellationToken: ct);
            }
            else
            {
                await ExistingTopology.RequireExchangeAsync(
                    _channel, RabbitMqIntegrationEventTransport.ExchangeName, ct);
            }

            return _channel;
        }
        finally
        {
            _gate.Release();
        }
    }
}
