Feature: Shared async persistence package with optimistic concurrency
  As a TSQR service developer
  I want one shared unit of work and repository for PostgreSQL
  So that every service detects concurrent writes and never loses data on a failed commit

  Background:
    Given a widget table whose identity column is the quoted column "WidgetId"
    And a widget repository that uses a typed integer widget id

  @unit @REQ-1
  Scenario: The persistence package is part of the solution and the publish workflow
    When the solution and the publish workflow are inspected
    Then the solution lists the TSQR.Common.Persistence project and its test project
    And the publish workflow tests and packs TSQR.Common.Persistence version 1.0.0

  @unit @REQ-2
  Scenario: Beginning a unit of work opens one connection and one transaction
    Given a unit of work that has not begun
    When the unit of work begins
    Then one connection is opened and one transaction is begun on it
    And the session exposes that connection and that transaction

  @unit @REQ-3
  Scenario Outline: Misusing the unit of work is rejected
    Given a unit of work in state "<state>"
    When the caller tries to "<action>"
    Then the call is rejected as an invalid operation

    Examples:
      | state     | action           |
      | begun     | begin again      |
      | not begun | commit           |
      | not begun | read the session |

  @unit @REQ-4
  Scenario: Committing commits once and releases the connection
    Given a unit of work that has begun
    When the unit of work commits
    Then the transaction is committed exactly once
    And the transaction and the connection are released

  @unit @REQ-5
  Scenario: A failed commit is never retried
    Given a unit of work that has begun
    And the database will reject the commit
    When the unit of work commits
    Then the commit failure reaches the caller unchanged
    And the commit was attempted exactly once
    And no second transaction was begun

  @unit @REQ-19
  Scenario: A failed commit releases the connection and ends the transaction
    Given a unit of work that has begun
    And the database will reject the commit
    When the unit of work commits
    Then the transaction and the connection are released
    And committing again is rejected as an invalid operation

  @unit @REQ-5 @REQ-19 @REQ-18
  Scenario: A commit rejected by PostgreSQL persists nothing
    Given a unit of work that has added two widgets with the same deferred unique code
    When the unit of work commits
    Then the commit fails with a PostgreSQL error
    And committing again is rejected as an invalid operation
    And no widget with that code is stored

  @unit @REQ-6
  Scenario Outline: Abandoning a unit of work discards its changes
    Given a unit of work that has added a widget
    When the unit of work is <ending>
    Then the transaction and the connection are released
    And the widget is not stored

    Examples:
      | ending                  |
      | rolled back             |
      | disposed without commit |

  @unit @REQ-7
  Scenario: Rolling back a unit of work that never began is harmless
    Given a unit of work that has not begun
    When the unit of work rolls back
    Then nothing fails

  @unit @REQ-8 @REQ-13
  Scenario: Adding a widget assigns the generated id and row version
    Given a unit of work that has begun
    When a new widget named "hammer" is added and the unit of work commits
    Then the widget has a positive typed id read from the returned "Id" column
    And the widget has a positive row version
    And a new unit of work can load the widget named "hammer"

  @unit @REQ-9
  Scenario: Loading a widget returns its current row version
    Given a stored widget named "saw"
    When the widget is loaded by its id
    Then the loaded widget is named "saw"
    And its row version equals the row's current xmin

  @unit @REQ-9
  Scenario: Loading a missing widget returns nothing
    When a widget is loaded by an id that is not stored
    Then no widget is returned

  @unit @REQ-10
  Scenario: Updating with the current row version succeeds
    Given a stored widget named "saw" loaded with its current row version
    When the widget is renamed to "jigsaw" and the unit of work commits
    Then the stored widget is named "jigsaw"
    And the widget's row version has changed

  @unit @REQ-10 @REQ-12 @REQ-18
  Scenario: Updating with a stale row version is a conflict
    Given a stored widget named "saw" loaded by two units of work
    And the first unit of work renames it to "bandsaw" and commits
    When the second unit of work renames it to "fretsaw"
    Then a concurrency conflict for entity "Widget" is raised
    And the stored widget is still named "bandsaw"

  @unit @REQ-11 @REQ-12 @REQ-18
  Scenario: Deleting with a stale row version is a conflict
    Given a stored widget named "drill" loaded by two units of work
    And the first unit of work renames it to "hammer drill" and commits
    When the second unit of work deletes it
    Then a concurrency conflict for entity "Widget" is raised
    And the stored widget still exists and is named "hammer drill"

  @unit @REQ-11
  Scenario: Deleting with the current row version removes the widget
    Given a stored widget named "chisel" loaded with its current row version
    When the widget is deleted and the unit of work commits
    Then no widget with that id is stored

  @unit @REQ-12
  Scenario Outline: Changing a widget that another writer deleted is a conflict
    Given a stored widget loaded by a unit of work
    And another unit of work deletes it and commits
    When the first unit of work tries to <change> the widget
    Then a concurrency conflict for entity "Widget" is raised

    Examples:
      | change |
      | update |
      | delete |

  @unit @REQ-12
  Scenario: The conflict is recognised by the web layer
    When a concurrency conflict for entity "Widget" is created
    Then it is recognised as a concurrency conflict with entity name "Widget"

  @unit @REQ-13
  Scenario: Default id conversion handles plain and typed integer ids
    Given a repository whose id is a plain integer
    When the repository converts ids to and from the database
    Then a stored id of type long becomes the integer id
    And an integer id is passed to the database unchanged
    And a typed integer id is passed to the database as its integer value

  @unit @REQ-13
  Scenario: A repository with a typed id overrides the id conversion
    Given a repository whose id is a typed integer widget id
    When the repository converts a stored id of 7 into a widget id
    Then the result is the widget id 7
    And both id conversions are overridable by a derived repository

  @unit @REQ-14
  Scenario: The persistence API is asynchronous only
    When the public methods of the repository, the unit of work and the connection factory are inspected
    Then every method apart from Dispose is asynchronous

  @unit @REQ-15
  Scenario: Registering persistence wires one shared unit of work per scope
    When persistence is registered with a connection string
    Then the connection factory is a singleton created by a factory method
    And the unit of work, the session and the inbox unit of work are the same instance within a scope
    And two scopes get different unit of work instances

  @unit @REQ-16
  Scenario: Disposing the container disposes the data source
    Given persistence is registered with a connection string
    When the service provider is disposed
    Then opening a connection from the factory fails because the data source is disposed

  @unit @REQ-17
  Scenario Outline: A missing connection string is rejected at registration
    When persistence is registered with a <kind> connection string
    Then the registration is rejected as an invalid argument

    Examples:
      | kind            |
      | missing         |
      | empty           |
      | whitespace-only |
