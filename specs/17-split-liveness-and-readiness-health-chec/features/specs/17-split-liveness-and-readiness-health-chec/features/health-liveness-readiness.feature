Feature: Liveness and readiness health checks are separate
  A TSQR service reports that its process is alive on the health path.
  It reports that it can serve traffic, database included, on the readiness path.
  A short database outage must not mark the service as not alive.

  @unit @REQ-1
  Scenario: The health path runs no check
    Given a service with an unhealthy check tagged "custom"
    When an anonymous caller requests the health path
    Then the response status is 200

  @unit @REQ-2
  Scenario: The health path stays up while the database is down
    Given a service whose database is unreachable
    When an anonymous caller requests the health path
    Then the response status is 200

  @unit @REQ-3
  Scenario: The readiness path fails while the database is down
    Given a service whose database is unreachable
    When an anonymous caller requests the readiness path
    Then the response status is 503

  @unit @REQ-4
  Scenario: The readiness path succeeds when the ready checks are healthy
    Given a service whose checks tagged "ready" are all healthy
    When an anonymous caller requests the readiness path
    Then the response status is 200

  @unit @REQ-5
  Scenario: Both paths accept callers without a token
    Given a service with the default authorization
    When a caller without a token requests the health path and the readiness path
    Then neither response status is 401 or 403
