namespace TSQR.Common.Messaging.RabbitMq;

public sealed class IntegrationEventConsumerOptions
{
    public const string SectionName = "RabbitMq:Consumer";

    public string ServiceName { get; set; } = string.Empty;
    public int DeliveryLimit { get; set; } = 5;
    public int PrefetchCount { get; set; } = 10;
}
