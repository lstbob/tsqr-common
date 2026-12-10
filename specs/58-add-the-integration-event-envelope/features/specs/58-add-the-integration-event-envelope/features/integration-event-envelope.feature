Feature: Every integration event carries the same envelope metadata
  A TSQR service publishes integration events through the outbox.
  Each event and each outbox row carries a version, the community and a correlation id.
  The event type is a stable contract name, and old outbox rows still load.

  @unit @REQ-1
  Scenario: A new integration event has version 1
    Given a new integration event without an explicit version
    When the envelope of the event is read
    Then the event version is 1

  @unit @REQ-1
  Scenario: An explicit event version is kept
    Given a new integration event with the event version 3
    When the envelope of the event is read
    Then the event version is 3

  @unit @REQ-2
  Scenario: A new integration event has no community and no correlation id
    Given a new integration event without a community and without a correlation id
    When the envelope of the event is read
    Then the community id is empty
    And the correlation id is empty

  @unit @REQ-2
  Scenario: A community and a correlation id are kept
    Given a new integration event with the community 42 and the correlation id "abc-123"
    When the envelope of the event is read
    Then the community id is 42
    And the correlation id is "abc-123"

  @unit @REQ-3
  Scenario: Publishing copies the envelope to the outbox message
    Given an integration event with version 2, the community 42 and the correlation id "abc-123"
    When the event is published to the cross-domain event bus
    Then one outbox message is enqueued
    And the outbox message has the event version 2
    And the outbox message has the community id 42
    And the outbox message has the correlation id "abc-123"

  @unit @REQ-4
  Scenario: Publishing uses the stable name of the event
    Given an integration event whose class is named "communities.member-joined-community"
    When the event is published to the cross-domain event bus
    Then the outbox message event type is "communities.member-joined-community"

  @unit @REQ-4
  Scenario: A renamed class keeps the same event type
    Given two integration event classes with different CLR names and the same stable name "communities.member-joined-community"
    When each event is published to the cross-domain event bus
    Then both outbox messages have the event type "communities.member-joined-community"

  @unit @REQ-5
  Scenario: An event class without a stable name keeps the CLR full name
    Given an integration event class without a stable name
    When the event is published to the cross-domain event bus
    Then the outbox message event type is the full name of the CLR type

  @unit @REQ-6
  Scenario Outline: An empty stable name is refused
    Given the stable event name "<name>"
    When the stable name is applied to an integration event class
    Then an argument exception is thrown

    Examples:
      | name |
      |      |
      |      |

  @unit @REQ-7
  Scenario: An outbox message survives JSON serialisation
    Given an outbox message with version 2, the community 42 and the correlation id "abc-123"
    When the outbox message is serialised to JSON and read back
    Then the read message has the event version 2
    And the read message has the community id 42
    And the read message has the correlation id "abc-123"
    And the read message has the same event id, event type, payload and occurrence time

  @unit @REQ-8
  Scenario: An old outbox row as JSON loads with the defaults
    Given an old outbox row with an event id, an event type, a payload and an occurrence time
    And the row has no event version, no community id and no correlation id
    When the row is loaded as an outbox message
    Then the event version is 1
    And the community id is empty
    And the correlation id is empty
    And the event type, payload and occurrence time are unchanged

  @unit @REQ-8
  Scenario: An old outbox row with attempts and an error keeps them
    Given an old outbox row with 3 attempts and the last error "timeout"
    When the row is loaded as an outbox message
    Then the attempts are 3
    And the last error is "timeout"
    And the event version is 1

  @unit @REQ-9
  Scenario Outline: Existing ways to create an outbox message still work
    Given code that creates an outbox message with <arguments> positional arguments
    When the outbox message is created
    Then the outbox message has the event version 1
    And the community id is empty
    And the correlation id is empty

    Examples:
      | arguments |
      | 4         |
      | 5         |
      | 6         |

  @unit @REQ-10
  Scenario: The package version is increased
    Given the TSQR.Common package
    When its version is read
    Then the version is 1.7.0
