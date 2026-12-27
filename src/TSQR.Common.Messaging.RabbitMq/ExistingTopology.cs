using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace TSQR.Common.Messaging.RabbitMq;

internal static class ExistingTopology
{
    public static Task RequireExchangeAsync(IChannel channel, string name, CancellationToken ct) =>
        RequireAsync("exchange", name, () => channel.ExchangeDeclarePassiveAsync(name, ct));

    public static Task RequireQueueAsync(IChannel channel, string name, CancellationToken ct) =>
        RequireAsync("queue", name, () => channel.QueueDeclarePassiveAsync(name, ct));

    private static async Task RequireAsync(string kind, string name, Func<Task> check)
    {
        try
        {
            await check();
        }
        catch (OperationInterruptedException ex) when (ex.ShutdownReason?.ReplyCode == Constants.NotFound)
        {
            throw new RabbitMqTopologyMissingException(kind, name, ex);
        }
    }
}
