# Requirements

- REQ-1 (event): When an OutboxMessage is published, the RabbitMQ transport shall publish it to the exchange tsqr.integration-events with the EventType of the message as the routing key.
- REQ-2 (event): When an OutboxMessage is published, the RabbitMQ transport shall set the AMQP properties message_id to the EventId, type to the EventType, timestamp to the OccurredOn time and delivery mode to persistent.
- REQ-3 (event): When an OutboxMessage is published, the RabbitMQ transport shall send the Payload of the message as the UTF-8 JSON body.
- REQ-4 (event): When an OutboxMessage with a correlation id is published, the RabbitMQ transport shall set the AMQP property correlation_id to that correlation id.
- REQ-5 (event): When an OutboxMessage is published, the RabbitMQ transport shall set the header event-version to the EventVersion of the message.
- REQ-6 (event): When an OutboxMessage with a community is published, the RabbitMQ transport shall set the header community_id to the CommunityId of the message.
- REQ-7 (unwanted): If an OutboxMessage has no CommunityId or no CorrelationId, then the RabbitMQ transport shall omit the community_id header and the correlation_id property.
- REQ-8 (event): When the broker confirms a published message, the RabbitMQ transport shall complete the publish call without an error.
- REQ-9 (unwanted): If the broker does not confirm a published message, then the RabbitMQ transport shall throw an IntegrationEventPublishException.
- REQ-10 (event): When the host starts, the RabbitMQ transport shall declare the durable topic exchange tsqr.integration-events.
- REQ-11 (unwanted): If the exchange tsqr.integration-events already exists when the host starts, then the RabbitMQ transport shall complete start-up without an error.
- REQ-12 (event): When AddTsqrRabbitMqTransport is called with a configuration, the RabbitMQ transport shall bind the options RabbitMq:Host, Port, User, Password and VirtualHost and register IIntegrationEventTransport.
- REQ-13 (unwanted): If RabbitMq:Host, RabbitMq:User or RabbitMq:Password is missing from the configuration, then the RabbitMQ transport shall fail options validation.
- REQ-14 (state): While a trace activity is current, the RabbitMQ transport shall write the trace context to the traceparent message header.
- REQ-15 (ubiquitous): The RabbitMQ transport package shall be the only TSQR package that references RabbitMQ.Client, so that TSQR.Common has no reference to it.
