Feature: Forwarded headers are trusted only from configured proxy networks
  A TSQR service sits behind the gateway.
  The rate limiter must count each real client on its own.
  The service trusts X-Forwarded-For only from the networks that the host lists.

  @unit @REQ-1 @REQ-6
  Scenario: Two clients behind a trusted gateway get separate rate limit buckets
    Given a service with a rate limit of 1 request per window
    And the trusted proxy network "127.0.0.0/8"
    When the gateway forwards a request for client "203.0.113.1"
    And the gateway forwards a request for client "203.0.113.2"
    Then both requests are accepted
    When the gateway forwards a second request for client "203.0.113.1"
    Then the response status is 429

  @unit @REQ-2
  Scenario: A spoofed forwarded header from an unknown peer is ignored
    Given a service with a rate limit of 1 request per window
    And the trusted proxy network "10.0.0.0/8"
    When a peer outside the trusted network sends a request with X-Forwarded-For "203.0.113.1"
    And the same peer sends a request with X-Forwarded-For "203.0.113.2"
    Then the second response status is 429

  @unit @REQ-3
  Scenario: No trusted network means no peer is trusted
    Given a service with a rate limit of 1 request per window
    And no trusted proxy network
    When a local peer sends a request with X-Forwarded-For "203.0.113.1"
    And the same peer sends a request with X-Forwarded-For "203.0.113.2"
    Then the second response status is 429

  @unit @REQ-4
  Scenario: The configuration key adds a trusted network
    Given a service with a rate limit of 1 request per window
    And the configuration value ForwardedHeaders:TrustedNetworks is "10.0.0.0/8;127.0.0.0/8"
    When the gateway forwards a request for client "203.0.113.1"
    And the gateway forwards a request for client "203.0.113.2"
    Then both requests are accepted

  @unit @REQ-5
  Scenario: An invalid network stops startup
    Given the trusted proxy network "not-a-network"
    When the service registers the API defaults
    Then registration fails with an InvalidOperationException that names "not-a-network"
