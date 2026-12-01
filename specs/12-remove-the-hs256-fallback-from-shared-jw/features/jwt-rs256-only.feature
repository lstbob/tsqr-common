Feature: The shared JWT validator accepts only RS256 tokens outside Development
  A TSQR service validates access tokens from autheo with the shared JWT validator.
  Outside Development, the validator accepts only RS256 tokens.
  A service with no RSA public key does not start.

  @unit @REQ-1 @REQ-5
  Scenario: A Production service with no public key does not start
    Given the environment is "Production"
    And the configuration has a symmetric JWT key of 38 characters
    And the configuration has no RSA public key
    When the service registers the TSQR API defaults
    Then the startup fails with a configuration error that names "RS256"

  @unit @REQ-1
  Scenario Outline: A non-Development service with only a symmetric key does not start
    Given the environment is "<environment>"
    And the configuration has a symmetric JWT key of 38 characters
    And the configuration has no RSA public key
    When the service registers the shared JWT validator for that environment
    Then the startup fails with a configuration error that names "RS256"

    Examples:
      | environment |
      | Production  |
      | Staging     |

  @unit @REQ-2
  Scenario: Registration without an environment requires an RSA public key
    Given the configuration has a symmetric JWT key of 38 characters
    And the configuration has no RSA public key
    When the service registers the shared JWT validator without an environment
    Then the startup fails with a configuration error that names "RS256"

  @unit @REQ-3
  Scenario: An HS256 token is rejected when an RS256 public key is configured
    Given the configuration has an RS256 public key with key id "test-key-1"
    And the configuration also has a symmetric JWT key of 38 characters
    And a token is signed with HS256 and the symmetric JWT key
    When the shared JWT validator validates the token
    Then the token is rejected

  @unit @REQ-3
  Scenario: An HS256 token is rejected in Development when an RS256 public key is configured
    Given the environment is "Development"
    And the configuration has an RS256 public key with key id "test-key-1"
    And the configuration also has a symmetric JWT key of 38 characters
    And a token is signed with HS256 and the symmetric JWT key
    When the shared JWT validator validates the token
    Then the token is rejected

  @unit @REQ-3
  Scenario: An HS256 token is rejected when an RS256 key ring is configured
    Given the configuration has an RS256 key ring with key id "test-key-1"
    And the configuration also has a symmetric JWT key of 38 characters
    And a token with key id "test-key-1" is signed with HS256 and the symmetric JWT key
    When the shared JWT validator validates the token
    Then the token is rejected

  @unit @REQ-3
  Scenario: An HS256 token that uses the public key as the secret is rejected
    Given the configuration has an RS256 public key with key id "test-key-1"
    And a token is signed with HS256 and the bytes of that public key
    When the shared JWT validator validates the token
    Then the token is rejected

  @unit @REQ-4
  Scenario: Development accepts an HS256 token when no public key is configured
    Given the environment is "Development"
    And the configuration has a symmetric JWT key of 38 characters
    And the configuration has no RSA public key
    And a token is signed with HS256 and the symmetric JWT key
    When the shared JWT validator validates the token
    Then the token is accepted

  @unit @REQ-4
  Scenario: Development still rejects a short symmetric key
    Given the environment is "Development"
    And the configuration has a symmetric JWT key of 9 characters
    When the service registers the shared JWT validator for that environment
    Then the startup fails with a configuration error that names "32"

  @unit @REQ-6
  Scenario: The package has the release version 1.5.0
    Given the TSQR.Common.WebApi assembly
    When I read its informational version
    Then the version is 1.5.0
