# TSQR.Common.Messaging.RabbitMq

RabbitMQ transport and consumer for TSQR integration events. Events travel on the durable topic exchange `tsqr.integration-events`; the routing key and the AMQP `type` are the stable event name, and the AMQP `message_id` is the event id.

## Publisher

```csharp
services.AddTsqrRabbitMqTransport(configuration);
```

```json
{ "RabbitMq": { "Host": "rabbitmq", "Port": 5672, "User": "app", "Password": "...", "VirtualHost": "/" } }
```

## Consumer

```csharp
services.AddTsqrIntegrationEventConsumer(configuration);
services.AddIntegrationEventHandler<ToolLoaned, ToolLoanedHandler>();
services.AddScoped<IInboxStore, DapperInboxStore>();
services.AddScoped<IInboxUnitOfWork, SqlInboxUnitOfWork>();
```

`AddIntegrationEventHandler<TEvent, THandler>()` maps `IntegrationEventNames.For<TEvent>()` to `TEvent` and registers `THandler` as a scoped `IIntegrationEventHandler<TEvent>`. Several handlers may serve one event.

| Key | Default | Meaning |
| --- | --- | --- |
| `RabbitMq:Consumer:ServiceName` | required | Names the queues and is the inbox `consumer`. |
| `RabbitMq:Consumer:DeliveryLimit` | 5 | Deliveries before the broker dead-letters a message. At least 1. |
| `RabbitMq:Consumer:PrefetchCount` | 10 | Unacknowledged messages per consumer. At least 1. |

### Topology

For service `S` the consumer declares at start:

- queue `S.integration-events`: durable quorum queue with `x-delivery-limit` and `x-dead-letter-exchange`, bound to `tsqr.integration-events` with the event name of each registered handler;
- exchange `S.integration-events.dlx`: durable fanout dead-letter exchange;
- queue `S.integration-events.dlq`: durable quorum queue bound to the dead-letter exchange.

### Topology that already exists

Set `RabbitMq:DeclareTopology` to `false` (the default is `true`) when the broker creates the topology. The publisher and the consumer then declare and bind nothing. They only make sure that the shared exchange and the queues exist. If one is missing, the start fails with a `RabbitMqTopologyMissingException` that names it.

The broker user then needs these permissions only:

| Permission | Pattern |
| --- | --- |
| configure | `^$` |
| write | `^tsqr\.integration-events$` |
| read | the queue and the dead-letter queue of the service |

The broker must also bind the queue with the event name of each handler. The consumer cannot see a missing binding or a missing dead-letter exchange.

### Delivery limit

Changing `DeliveryLimit` on an existing queue makes the redeclare fail with `PRECONDITION_FAILED`. Recreate the queue, or set the limit with a policy instead.

### Guarantees

Delivery is at-least-once. For each message the consumer begins a transaction, calls `IInboxStore.TryBeginAsync(messageId, ServiceName)`, calls the handlers, commits, then acks. A message that the inbox already holds is acked without calling a handler. If a handler or the commit fails, the transaction is rolled back and the message is rejected with requeue, so the broker redelivers it up to `DeliveryLimit` times and then moves it to the DLQ. A message with no valid GUID `message_id`, an unregistered type or an unreadable body goes to the DLQ at once.

### Inbox table

```sql
create table integration_event_inbox (
    event_id uuid not null,
    consumer text not null,
    processed_at timestamptz not null default now(),
    primary key (event_id, consumer)
);
```

```csharp
public sealed class DapperInboxStore(ISqlUnitOfWork unitOfWork) : IInboxStore
{
    public async Task<bool> TryBeginAsync(Guid eventId, string consumer, CancellationToken cancellationToken = default)
    {
        var rows = await unitOfWork.Connection.ExecuteAsync(new CommandDefinition(
            "insert into integration_event_inbox (event_id, consumer) values (@eventId, @consumer) " +
            "on conflict (event_id, consumer) do nothing",
            new { eventId, consumer },
            unitOfWork.Transaction,
            cancellationToken: cancellationToken));
        return rows == 1;
    }
}

public sealed class SqlInboxUnitOfWork(ISqlUnitOfWork unitOfWork) : IInboxUnitOfWork
{
    public Task BeginAsync(CancellationToken cancellationToken = default) => unitOfWork.BeginAsync(cancellationToken);
    public Task CommitAsync(CancellationToken cancellationToken = default) => unitOfWork.CommitAsync(cancellationToken);
    public Task RollbackAsync(CancellationToken cancellationToken = default) => unitOfWork.RollbackAsync(cancellationToken);
}
```

The handlers must write through the same unit of work, so that the inbox row and the side effect commit together.
