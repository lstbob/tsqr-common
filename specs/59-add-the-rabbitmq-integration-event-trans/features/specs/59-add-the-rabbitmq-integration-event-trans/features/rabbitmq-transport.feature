Feature: Publish integration events to RabbitMQ
  The outbox publisher hands each OutboxMessage to the RabbitMQ transport.
  The transport publishes it to the topic exchange with confirms and fails loudly when the broker does not confirm.

  @unit @REQ-1
  Scenario: The event type is the routing key
    Given an outbox message of type "community.member-joined.v1"
    When the transport publishes the message
    Then the message goes to the exchange "tsqr.integration-events"
    And the routing key is "community.member-joined.v1"

  @unit @REQ-2
  Scenario: Identity and timing are set as AMQP properties
    Given an outbox message with an event id, a type and an occurred-on time
    When the transport publishes the message
    Then the message id is the event id
    And the message type is the event type
    And the timestamp is the occurred-on time
    And the delivery mode is persistent

  @unit @REQ-3
  Scenario: The payload is the body
    Given an outbox message with the payload {"name":"anna"}
    When the transport publishes the message
    Then the body is the UTF-8 text {"name":"anna"}

  @unit @REQ-4
  Scenario: The correlation id is set
    Given an outbox message with the correlation id "abc-123"
    When the transport publishes the message
    Then the correlation id property is "abc-123"

  @unit @REQ-5
  Scenario: The event version is a header
    Given an outbox message with the event version 2
    When the transport publishes the message
    Then the header event-version is 2

  @unit @REQ-6
  Scenario: The community is a header
    Given an outbox message for the community 42
    When the transport publishes the message
    Then the header community_id is 42

  @unit @REQ-7
  Scenario: Missing community and correlation id are omitted
    Given an outbox message without a community and without a correlation id
    When the transport publishes the message
    Then there is no community_id header
    And there is no correlation id property

  @unit @REQ-8
  Scenario: A confirmed publish completes
    Given a broker that confirms every message
    When the transport publishes a message
    Then the call completes without an error

  @unit @REQ-9
  Scenario: A missing confirm raises an error
    Given a broker that does not confirm the message
    When the transport publishes a message
    Then an IntegrationEventPublishException is thrown

  @unit @REQ-9
  Scenario: A missing confirm against a real broker raises an error
    Given a RabbitMQ broker that cannot confirm the publish
    When the transport publishes a message
    Then an exception is thrown

  @unit @REQ-1 @REQ-2 @REQ-3 @REQ-4 @REQ-5 @REQ-6
  Scenario: A message published to a real broker arrives with the correct properties
    Given a RabbitMQ container with a queue bound to the exchange "tsqr.integration-events"
    When the transport publishes an outbox message with a correlation id and a community
    Then the queue holds one message with the routing key, message id, type, timestamp, correlation id, persistent delivery mode and headers of the outbox message

  @unit @REQ-10
  Scenario: The exchange is declared at start-up
    Given a RabbitMQ container without the exchange "tsqr.integration-events"
    When the host starts
    Then the exchange "tsqr.integration-events" exists as a durable topic exchange

  @unit @REQ-11
  Scenario: Declaring the exchange twice does not fail
    Given a RabbitMQ container where the exchange "tsqr.integration-events" already exists
    When the host starts
    Then the start-up completes without an error

  @unit @REQ-12
  Scenario: The transport is registered from configuration
    Given a configuration with RabbitMq Host, Port, User, Password and VirtualHost
    When AddTsqrRabbitMqTransport is called
    Then the options hold those five values
    And an IIntegrationEventTransport can be resolved

  @unit @REQ-13
  Scenario Outline: A missing required setting fails validation
    Given a configuration without RabbitMq <setting>
    When the options are resolved
    Then an options validation error is raised

    Examples:
      | setting  |
      | Host     |
      | User     |
      | Password |

  @unit @REQ-14
  Scenario: The trace context travels in the message headers
    Given a current trace activity
    When the transport publishes a message
    Then the traceparent header carries the trace id of the activity

  @unit @REQ-14
  Scenario: No activity means no trace header
    Given no current trace activity
    When the transport publishes a message
    Then the message is published without a traceparent header

  @unit @REQ-15
  Scenario: TSQR.Common stays free of the RabbitMQ client
    Given the TSQR.Common assembly
    When its referenced assemblies are listed
    Then RabbitMQ.Client is not among them
