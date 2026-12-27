namespace TSQR.Common.Messaging.RabbitMq;

public sealed class RabbitMqTopologyMissingException : Exception
{
    public RabbitMqTopologyMissingException(string kind, string name, Exception innerException)
        : base($"The RabbitMQ {kind} '{name}' does not exist, and RabbitMq:DeclareTopology is false.", innerException)
    {
    }
}
