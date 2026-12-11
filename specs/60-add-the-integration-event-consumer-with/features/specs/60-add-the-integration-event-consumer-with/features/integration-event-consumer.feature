Feature: Integration-event consumer with inbox and dead-letter queue
  As a TSQR service that receives integration events from other services
  I want a hosted consumer that handles each event once and parks poison messages
  So that redeliveries never apply a side effect twice and failures do not block the queue

  @unit @REQ-1
  Scenario: The inbox and transaction ports live in the shared package without the broker client
    Given the TSQR.Common package
    When its public messaging contracts are inspected
    Then it declares an inbox store that reports whether an event is new for a consumer
    And it declares an inbox unit of work that begins, commits and rolls back a transaction
    And it has no reference to the RabbitMQ client

  @unit @REQ-2
  Scenario: A handler is mapped from the stable event name
    Given an event type named "community.member-joined.v1"
    When a handler for that event type is registered
    Then the event name "community.member-joined.v1" maps to that event type
    And the handler resolves as a scoped handler of that event type

  @unit @REQ-2
  Scenario: An event type without a name attribute is mapped by its full type name
    Given an event type without a stable name attribute
    When a handler for that event type is registered
    Then the full type name of the event maps to that event type

  @unit @REQ-2
  Scenario: Registering the same handler twice adds it once
    Given a handler registered for an event type
    When the same handler is registered again for the same event type
    Then the event type has one handler

  @unit @REQ-3
  Scenario: Two event types with the same name are rejected
    Given a handler registered for an event type named "tool.loaned.v1"
    When a handler is registered for a different event type also named "tool.loaned.v1"
    Then the registration fails with an invalid operation error

  @unit @REQ-4
  Scenario: The consumer is registered from configuration
    Given a configuration with the consumer service name "support"
    When the integration-event consumer is added
    Then the service name is "support"
    And the delivery limit is 5
    And the prefetch count is 10
    And the consumer is registered as a hosted service
    And the RabbitMQ connection options are bound

  @unit @REQ-5
  Scenario Outline: An invalid consumer setting fails validation
    Given a configuration where the consumer setting <setting> is <value>
    When the consumer options are read
    Then options validation fails

    Examples:
      | setting       | value   |
      | ServiceName   | missing |
      | ServiceName   | blank   |
      | DeliveryLimit | 0       |
      | PrefetchCount | 0       |

  @unit @REQ-6
  Scenario: The queue names derive from the service name
    Given the consumer service name "support"
    When the consumer topology is built
    Then the queue is "support.integration-events"
    And the dead-letter exchange is "support.integration-events.dlx"
    And the dead-letter queue is "support.integration-events.dlq"

  @unit @REQ-7
  Scenario: The queue is a quorum queue with a delivery limit and a dead-letter exchange
    Given the consumer service name "support" and a delivery limit of 3
    When the consumer topology is built
    Then the queue type is quorum
    And the delivery limit of the queue is 3
    And the dead-letter exchange of the queue is "support.integration-events.dlx"

  @unit @REQ-8
  Scenario: Each registered event name is a routing key
    Given handlers registered for "tool.loaned.v1" and "tool.returned.v1"
    When the consumer topology is built
    Then the routing keys are "tool.loaned.v1" and "tool.returned.v1"

  @integration @REQ-8
  Scenario: The queues and bindings exist once the consumer has started
    Given a running broker
    And a consumer for service "support" with a handler for "tool.loaned.v1"
    When the consumer starts
    Then the queue "support.integration-events" exists and is bound to "tsqr.integration-events" with "tool.loaned.v1"
    And the queue "support.integration-events.dlq" exists

  @unit @REQ-9
  Scenario: A new event is handled inside one transaction and then acknowledged
    Given a consumer for service "support" with a handler for "tool.loaned.v1"
    And the inbox does not hold the event
    When a message of type "tool.loaned.v1" with a new message id arrives
    Then the transaction begins, the inbox records the event for "support", the handler runs and the transaction commits in that order
    And the message is acknowledged

  @unit @REQ-9
  Scenario: The payload is read with web JSON defaults
    Given a consumer with a handler for "tool.loaned.v1"
    When a message arrives with the camel-case body {"toolId":7}
    Then the handler receives an event whose tool id is 7

  @unit @REQ-9
  Scenario: Every handler of the event is called
    Given two handlers registered for "tool.loaned.v1"
    When a message of type "tool.loaned.v1" with a new message id arrives
    Then both handlers receive the event

  @unit @REQ-10
  Scenario: An already-processed event is acknowledged without calling the handler
    Given the inbox already holds the event for service "support"
    When the message for that event arrives again
    Then the handler is not called
    And the transaction is rolled back
    And the message is acknowledged

  @unit @REQ-11
  Scenario: A failing handler rolls back and asks the broker to retry
    Given a handler that throws an error
    When a message for that handler arrives
    Then the transaction is rolled back and not committed
    And the message is rejected with requeue

  @unit @REQ-11
  Scenario: A failing commit asks the broker to retry
    Given a transaction whose commit throws an error
    When a message for a registered event arrives
    Then the transaction is rolled back
    And the message is rejected with requeue

  @unit @REQ-11
  Scenario: Processing cancelled by shutdown asks the broker to retry
    Given the consumer is stopping
    When a message for a registered event is being handled
    Then the transaction is rolled back
    And the message is rejected with requeue

  @unit @REQ-12
  Scenario Outline: A poison message is dead-lettered at once
    Given a consumer with a handler for "tool.loaned.v1"
    When a message arrives with <defect>
    Then no transaction begins and no handler is called
    And the message is rejected without requeue

    Examples:
      | defect                          |
      | no message id                   |
      | a message id that is not a GUID |
      | the unregistered type "x.y.v1"  |
      | a body that is not valid JSON   |
      | the JSON body null              |

  @integration @REQ-13 @REQ-9
  Scenario: A duplicate message calls the handler one time
    Given a running broker and a PostgreSQL database with the inbox table
    And a started consumer for a new service with a handler that records each call in the database
    When the same message id is published twice
    Then the handler has recorded exactly one call
    And the inbox holds exactly one row for the event and the service
    And the queue of the service is empty

  @integration @REQ-14 @REQ-7 @REQ-11
  Scenario: A handler that always fails sends the message to the DLQ after the limit
    Given a running broker and a PostgreSQL database with the inbox table
    And a started consumer for a new service with a delivery limit of 2 and a handler that always fails
    When one message for that handler is published
    Then the message arrives in the dead-letter queue of the service
    And the queue of the service is empty
    And the inbox holds no row for the event
    And the handler was called at least once and at most three times

  @integration @REQ-15
  Scenario: A consumer that was stopped gets the messages that arrived while it was down
    Given a running broker and a PostgreSQL database with the inbox table
    And a consumer for a new service that was started and then stopped
    And three messages for its handler were published while it was stopped
    When a new consumer for the same service starts
    Then the handler has recorded all three events

  @unit @REQ-16
  Scenario: The package README documents the consumer and the inbox table
    Given the TSQR.Common.Messaging.RabbitMq package
    When its README is read
    Then it shows how to register a handler and the consumer options
    And it names the queue, the dead-letter exchange and the dead-letter queue
    And it gives the table integration_event_inbox with event_id uuid, consumer text, processed_at timestamptz and the primary key (event_id, consumer)
    And the README is packed into the NuGet package
