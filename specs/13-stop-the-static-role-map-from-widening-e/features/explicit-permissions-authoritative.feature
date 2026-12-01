Feature: Explicit permission claims are authoritative over the static role map
  A TSQR service authorises a request against a named permission.
  When the access token carries permission claims, only those claims decide.
  Tokens issued before permission claims existed still use the role map during the transition,
  and each use of that fallback is logged as a warning.

  @unit @REQ-1 @REQ-2 @REQ-5
  Scenario: A coordinator whose permissions no longer include managing communities is denied
    Given an authenticated user with the role "LocationCoordinator"
    And the user's token carries the permissions "members.register" and "tools.manage"
    When the user is authorised for the permission "communities.manage"
    Then access is denied
    And no role-map fallback warning is logged

  @unit @REQ-1 @REQ-5
  Scenario: A coordinator whose permissions include managing communities is granted
    Given an authenticated user with the role "LocationCoordinator"
    And the user's token carries the permission "communities.manage"
    When the user is authorised for the permission "communities.manage"
    Then access is granted
    And no role-map fallback warning is logged

  @unit @REQ-2
  Scenario: An admin token with a space-separated permissions claim is not widened by the role
    Given an authenticated user with the role "Admin"
    And the user's token carries a "permissions" claim with the value "members.register tools.manage"
    When the user is authorised for the permission "users.manage"
    Then access is denied

  @unit @REQ-2
  Scenario: An empty permission claim still disables the role map
    Given an authenticated user with the role "Admin"
    And the user's token carries a "permission" claim with an empty value
    When the user is authorised for the permission "users.manage"
    Then access is denied

  @unit @REQ-3 @REQ-4
  Scenario: A legacy token without permission claims is still granted from its role
    Given an authenticated user with the role "LocationCoordinator"
    And the user's token carries no permission claims
    When the user is authorised for the permission "communities.manage"
    Then access is granted
    And one role-map fallback warning naming "communities.manage" is logged

  @unit @REQ-3 @REQ-4
  Scenario: A legacy token whose role lacks the permission is denied and the fallback is logged
    Given an authenticated user with the role "Regular"
    And the user's token carries no permission claims
    When the user is authorised for the permission "tools.manage"
    Then access is denied
    And one role-map fallback warning naming "tools.manage" is logged

  @unit @REQ-3
  Scenario: An authenticated user with neither roles nor permissions is denied
    Given an authenticated user with no role
    And the user's token carries no permission claims
    When the user is authorised for the permission "users.manage"
    Then access is denied

  @unit @REQ-6
  Scenario: An anonymous user is denied
    Given an unauthenticated user
    When the user is authorised for the permission "users.manage"
    Then access is denied
