# Requirements

- REQ-1 (state): While an authenticated principal carries at least one claim of type `permission` or `permissions`, the permission authorization handler shall grant a permission requirement only when one of those claim values matches the required permission.
- REQ-2 (unwanted): If an authenticated principal carries at least one claim of type `permission` or `permissions` and none of the values matches the required permission, then the permission authorization handler shall deny the requirement regardless of what the static role map grants to the principal's roles.
- REQ-3 (state): While an authenticated principal carries no claim of type `permission` or `permissions`, the permission authorization handler shall grant a permission requirement when the static role map grants the required permission to one of the principal's role claims.
- REQ-4 (event): When the permission authorization handler evaluates the static role-map fallback, the permission authorization handler shall log one warning that names the required permission.
- REQ-5 (state): While an authenticated principal carries at least one claim of type `permission` or `permissions`, the permission authorization handler shall not log the role-map fallback warning.
- REQ-6 (unwanted): If the principal is not authenticated, then the permission authorization handler shall deny the permission requirement.
