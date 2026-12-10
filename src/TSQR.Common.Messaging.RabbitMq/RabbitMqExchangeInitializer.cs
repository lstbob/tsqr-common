using Microsoft.Extensions.Hosting;

namespace TSQR.Common.Messaging.RabbitMq;

public sealed class RabbitMqExchangeInitializer : IHostedService
{
    private readonly RabbitMqPublishChannel _channel;

    public RabbitMqExchangeInitializer(RabbitMqPublishChannel channel) => _channel = channel;

    public Task StartAsync(CancellationToken cancellationToken) => _channel.EnsureExchangeAsync(cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
