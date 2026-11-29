Feature: Patched Microsoft.OpenApi dependency in TSQR.Common.WebApi
  Services that use the TSQR.Common.WebApi package must not get a vulnerable Microsoft.OpenApi package.

  @REQ-1 @unit
  Scenario: The package loads a patched Microsoft.OpenApi assembly
    Given the TSQR.Common.WebApi package with OpenAPI support
    When the Microsoft.OpenApi assembly loads in the test host
    Then the loaded version is 2.7.5 or later

  @REQ-2 @unit
  Scenario: The package has the release version 1.4.1
    Given the TSQR.Common.WebApi package
    When the informational version of its assembly is read
    Then the version is 1.4.1

  @REQ-3 @unit
  Scenario: The vulnerability scan finds no vulnerable package
    Given the TSQR.Common.WebApi project
    When the vulnerability scan runs with transitive packages included
    Then the scan output has no High line
    And the scan output has no Critical line
