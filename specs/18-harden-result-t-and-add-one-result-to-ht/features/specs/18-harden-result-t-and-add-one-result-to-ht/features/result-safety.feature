Feature: Safe Result type
  As a service developer
  I want a Result that cannot hide a failure
  So that a missing check is a clear error and not a silent default

  @unit @REQ-1
  Scenario: Reading the value of a failed result
    Given a failed result with a not found error
    When the code reads the value of the result
    Then an invalid operation error is raised

  @unit @REQ-2 @REQ-3
  Scenario: A default result is a failure with an error
    Given a result that is the default value of its type
    When the code reads the state and the error of the result
    Then the result is a failure
    And the result has an error that is not the none error

  @unit @REQ-1 @REQ-2
  Scenario: Reading the value of a default result
    Given a result that is the default value of its type
    When the code reads the value of the result
    Then an invalid operation error is raised

  @unit @REQ-4
  Scenario: The none error is not a validation error
    Given the none error
    When the code checks the type of the none error
    Then the none error is not a validation error

  @unit @REQ-5
  Scenario Outline: A failure needs a real error
    When the code creates a failure with <error>
    Then an argument error is raised

    Examples:
      | error      |
      | no error   |
      | none error |

  @unit @REQ-6
  Scenario Outline: New error types carry a code and a message
    Given a <type> with code "X.Code" and message "Some message"
    When the code reads the code and the message of the error
    Then the error has code "X.Code" and message "Some message"

    Examples:
      | type              |
      | ConflictError     |
      | ForbiddenError    |
      | UnauthorizedError |

  @unit @REQ-7
  Scenario: Match calls the success function for a success
    Given a successful result with the value 5
    When the code matches the result with a success function and a failure function
    Then only the success function runs

  @unit @REQ-7
  Scenario: Match calls the failure function for a failure
    Given a failed result with a conflict error
    When the code matches the result with a success function and a failure function
    Then only the failure function runs

  @unit @REQ-8
  Scenario: Map changes the value of a success
    Given a successful result with the value 5
    When the code maps the value to its text
    Then the result is a success with the value "5"

  @unit @REQ-9
  Scenario: Map keeps the error of a failure
    Given a failed result with a conflict error
    When the code maps the value to its text
    Then the result is a failure with the same conflict error
    And the map function did not run

  @unit @REQ-10
  Scenario: Bind returns the inner result of a success
    Given a successful result with the value 5
    When the code binds a function that returns a failed result with a forbidden error
    Then the result is a failure with the forbidden error

  @unit @REQ-11
  Scenario: Bind keeps the error of a failure
    Given a failed result with a conflict error
    When the code binds a function that returns a successful result
    Then the result is a failure with the same conflict error
    And the bind function did not run
