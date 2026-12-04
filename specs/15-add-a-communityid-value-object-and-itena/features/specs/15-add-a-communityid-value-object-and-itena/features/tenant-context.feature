Feature: One tenant context reads the community from the signed claim
  A TSQR service reads the active community only through the tenant context.
  The tenant context takes the community from the signed community_id claim.
  A missing or invalid claim gives an HTTP 403 problem response.

  @unit @REQ-1
  Scenario: A valid claim gives the typed community id
    Given an authenticated user with the community_id claim "42"
    When the service reads the community from the tenant context
    Then the community id is 42

  @unit @REQ-1
  Scenario: Two claims with the same value give the community id
    Given an authenticated user with the community_id claim "7" two times
    When the service reads the community from the tenant context
    Then the community id is 7

  @unit @REQ-2
  Scenario: A user without a community_id claim is refused
    Given an authenticated user with no community_id claim
    When the service reads the community from the tenant context
    Then the tenant context throws a tenant claim exception

  @unit @REQ-2
  Scenario: A user with an empty community_id claim is refused
    Given an authenticated user with the community_id claim ""
    When the service reads the community from the tenant context
    Then the tenant context throws a tenant claim exception

  @unit @REQ-2
  Scenario: A request without an HTTP context is refused
    Given no HTTP context exists
    When the service reads the community from the tenant context
    Then the tenant context throws a tenant claim exception

  @unit @REQ-3
  Scenario Outline: A claim that is not a positive whole number is refused
    Given an authenticated user with the community_id claim "<value>"
    When the service reads the community from the tenant context
    Then the tenant context throws a tenant claim exception

    Examples:
      | value       |
      | abc         |
      | 0           |
      | -5          |
      | +5          |
      |  5          |
      | 4.5         |
      | 99999999999 |

  @unit @REQ-4
  Scenario: A user with two different community_id values is refused
    Given an authenticated user with the community_id claims "1" and "2"
    When the service reads the community from the tenant context
    Then the tenant context throws a tenant claim exception

  @unit @REQ-5
  Scenario: A missing claim gives a 403 problem response
    Given the tenant context threw a tenant claim exception for a missing claim
    When the exception handler handles the exception
    Then the response status is 403
    And the response content type is "application/problem+json"
    And the problem title is "Forbidden"
    And the problem detail is "A valid community_id claim is required."

  @unit @REQ-5
  Scenario: The 403 response carries the correlation id and not the claim value
    Given the request has the correlation id "corr-1"
    And the tenant context threw a tenant claim exception for the claim value "abc"
    When the exception handler handles the exception
    Then the problem has the correlationId "corr-1"
    And the response body does not contain "abc"

  @unit @REQ-6
  Scenario: The API defaults register a scoped tenant context
    Given a web application builder with the TSQR API defaults
    When a service scope resolves the tenant context two times in different scopes
    Then each scope gets its own tenant context instance

  @unit @REQ-7
  Scenario Outline: A community id below one is refused by the factory
    When a community id is created from <value>
    Then the result is a failure with a validation error

    Examples:
      | value |
      | 0     |
      | -1    |

  @unit @REQ-7
  Scenario: A positive number gives a community id
    When a community id is created from 3
    Then the result is a success with the value 3
