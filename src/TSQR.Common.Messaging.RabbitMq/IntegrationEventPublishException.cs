namespace TSQR.Common.Messaging.RabbitMq;

public sealed class IntegrationEventPublishException : Exception
{
    public IntegrationEventPublishException(string message)
        : base(message)
    {
    }

    public IntegrationEventPublishException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
