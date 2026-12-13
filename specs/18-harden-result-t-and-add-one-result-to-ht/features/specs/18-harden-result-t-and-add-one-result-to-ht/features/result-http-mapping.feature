Feature: Map a Result to an HTTP response
  As a service developer
  I want one mapping from an error to an HTTP problem response
  So that all services answer the same way

  @unit @REQ-12
  Scenario: A validation error gives 400
    Given a failed result with a ValidationError that has code "E.Code" and message "Some message"
    When the result is mapped with ToActionResult
    Then the response status is 400

  @unit @REQ-13
  Scenario: An unauthorized error gives 401
    Given a failed result with an UnauthorizedError that has code "E.Code" and message "Some message"
    When the result is mapped with ToActionResult
    Then the response status is 401

  @unit @REQ-14
  Scenario: A forbidden error gives 403
    Given a failed result with a ForbiddenError that has code "E.Code" and message "Some message"
    When the result is mapped with ToActionResult
    Then the response status is 403

  @unit @REQ-15
  Scenario: A not found error gives 404
    Given a failed result with a NotFoundError that has code "E.Code" and message "Some message"
    When the result is mapped with ToActionResult
    Then the response status is 404

  @unit @REQ-16
  Scenario: A conflict error gives 409
    Given a failed result with a ConflictError that has code "E.Code" and message "Some message"
    When the result is mapped with ToActionResult
    Then the response status is 409

  @unit @REQ-17
  Scenario: A domain error gives 422
    Given a failed result with a DomainError that has code "E.Code" and message "Some message"
    When the result is mapped with ToActionResult
    Then the response status is 422

  @unit @REQ-18
  Scenario: An unknown error type gives a 500 without its message
    Given a failed result with a custom error that has message "secret detail"
    When the result is mapped with ToActionResult
    Then the response status is 500
    And the response body does not contain "secret detail"

  @unit @REQ-18
  Scenario: A default result gives a 500
    Given a result that is the default value of its type
    When the result is mapped with ToActionResult
    Then the response status is 500

  @unit @REQ-19
  Scenario: The problem body follows RFC 7807
    Given a failed result with a NotFoundError that has code "Tool.NotFound" and message "Tool 7 was not found."
    When the result is mapped with ToActionResult
    Then the response content type is "application/problem+json"
    And the body has status 404, a title, the detail "Tool 7 was not found." and the code "Tool.NotFound"

  @unit @REQ-20
  Scenario: The problem body carries the trace and correlation ids
    Given a request with the correlation id "corr-1"
    And a failed result with a ConflictError
    When the result is mapped with ToActionResult
    Then the body has a traceId extension
    And the body has the correlationId extension "corr-1"

  @unit @REQ-21
  Scenario: A successful value gives 200
    Given a successful result with the value 5
    When the result is mapped with ToActionResult
    Then the response status is 200
    And the response value is 5

  @unit @REQ-22
  Scenario: A successful result without a value gives 204
    Given a successful result without a value
    When the result is mapped with ToActionResult
    Then the response status is 204

  @unit @REQ-23
  Scenario: A success function chooses the success response
    Given a successful result with the value 5
    When the result is mapped with ToActionResult and a success function that returns 201
    Then the response status is 201
