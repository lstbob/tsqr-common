namespace TSQR.Common.Messaging.RabbitMq;

public enum IntegrationEventConsumeOutcome
{
    Ack,
    Retry,
    DeadLetter,
}
