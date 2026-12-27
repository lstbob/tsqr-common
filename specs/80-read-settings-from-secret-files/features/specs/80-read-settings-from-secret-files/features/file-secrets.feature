Feature: Read settings from secret files
  A service takes its secrets from files in a folder, so that Docker Compose,
  Vault Agent or Kubernetes can write them without a change in the service.

  @unit @REQ-1
  Scenario: The file name gives the setting name
    Given a secrets folder with a file "Email__SmtpPassword" that contains "dummy-smtp-value"
    When the service adds the file secrets from that folder
    Then the setting "Email:SmtpPassword" is "dummy-smtp-value"

  @unit @REQ-2
  Scenario: A value in a file wins over an environment variable
    Given a secrets folder with a file "Dummy__Token" that contains "dummy-file-value"
    And the environment variable "Dummy__Token" is "dummy-env-value"
    When the service adds the file secrets from that folder
    Then the setting "Dummy:Token" is "dummy-file-value"

  @unit @REQ-3
  Scenario: A value in a file wins over an empty environment variable
    Given a secrets folder with a file "Dummy__Token" that contains "dummy-file-value"
    And the environment variable "Dummy__Token" is empty
    When the service adds the file secrets from that folder
    Then the setting "Dummy:Token" is "dummy-file-value"

  @unit @REQ-4
  Scenario Outline: One line break at the end of the file is not part of the value
    Given a secrets folder with a file "Dummy__Token" that contains "<content>"
    When the service adds the file secrets from that folder
    Then the setting "Dummy:Token" is "<value>"

    Examples:
      | content                  | value                  |
      | dummy-value\n            | dummy-value            |
      | dummy-value\r\n          | dummy-value            |
      | dummy-value\n\n          | dummy-value\n          |
      | dummy-value              | dummy-value            |

  @unit @REQ-5
  Scenario: A missing folder does not stop the service
    Given a secrets folder that does not exist
    And the setting "Dummy:Other" is "dummy-other-value" in the other sources
    When the service adds the file secrets from that folder
    Then no error occurs
    And the setting "Dummy:Other" is "dummy-other-value"

  @unit @REQ-6
  Scenario: A file that cannot be read stops the service
    Given a secrets folder with a file "Dummy__Token" that contains "dummy-locked-value"
    And the file cannot be read
    When the service adds the file secrets from that folder
    Then the service fails to start with an error

  @unit @REQ-7
  Scenario: No log message or error message contains a secret value
    Given a secrets folder with a file "Dummy__Token" that contains "dummy-secret-value"
    And a log provider that records every message
    When the service adds the file secrets from that folder and starts
    Then no recorded log message contains "dummy-secret-value"

  @unit @REQ-7
  Scenario: The error for an unreadable file does not contain the value
    Given a secrets folder with a file "Dummy__Token" that contains "dummy-locked-value"
    And the file cannot be read
    When the service adds the file secrets from that folder
    Then the error message does not contain "dummy-locked-value"

  @unit @REQ-8
  Scenario: The default folder is /run/secrets
    When the service adds the file secrets without a folder
    Then the folder that is used is "/run/secrets"

  @unit @REQ-9
  Scenario Outline: An empty folder name is rejected
    When the service adds the file secrets from the folder "<folder>"
    Then an ArgumentException is raised

    Examples:
      | folder |
      |        |
      |        |

  @unit @REQ-10
  Scenario: The package version is increased
    When the project file of TSQR.Common.WebApi is read
    Then the package version is "1.7.0"
