# Requirements

- REQ-1 (ubiquitous): The TSQR.Common messaging package shall give every IntegrationEvent an EventVersion of 1 unless a different version is set.
- REQ-2 (ubiquitous): The TSQR.Common messaging package shall give every IntegrationEvent a CommunityId and a CorrelationId that are both null unless a value is set.
- REQ-3 (event): When an integration event is published, the TSQR.Common messaging package shall enqueue an OutboxMessage with the EventVersion, CommunityId and CorrelationId of the event.
- REQ-4 (event): When an integration event whose class has an IntegrationEventName attribute is published, the TSQR.Common messaging package shall enqueue an OutboxMessage whose EventType is the name from the attribute.
- REQ-5 (unwanted): If an integration event class has no IntegrationEventName attribute, then the TSQR.Common messaging package shall use the full name of the CLR type as the EventType of the OutboxMessage.
- REQ-6 (unwanted): If the name given to the IntegrationEventName attribute is null, empty or whitespace, then the TSQR.Common messaging package shall throw an ArgumentException.
- REQ-7 (ubiquitous): The TSQR.Common messaging package shall serialise an OutboxMessage to JSON and deserialise it back with the same EventVersion, CommunityId and CorrelationId.
- REQ-8 (unwanted): If an outbox row has no EventVersion, CommunityId or CorrelationId, then the TSQR.Common messaging package shall load it as an OutboxMessage with EventVersion 1 and null CommunityId and CorrelationId.
- REQ-9 (ubiquitous): The TSQR.Common messaging package shall keep the OutboxMessage constructor shapes with four, five and six positional arguments.
- REQ-10 (ubiquitous): The TSQR.Common messaging package shall have the package version 1.7.0.
