# Requirements

- REQ-1 (ubiquitous): The tenant context shall return the community from the signed community_id claim as a CommunityId.
- REQ-2 (unwanted): If the authenticated principal has no community_id claim or only an empty one, then the tenant context shall throw a TenantClaimException.
- REQ-3 (unwanted): If the community_id claim is not a positive whole number in invariant digits, then the tenant context shall throw a TenantClaimException.
- REQ-4 (unwanted): If the principal carries community_id claims with more than one distinct value, then the tenant context shall throw a TenantClaimException.
- REQ-5 (event): When a TenantClaimException reaches the exception handler, the exception handler shall write an HTTP 403 application/problem+json response with a fixed detail text that has no claim value.
- REQ-6 (ubiquitous): The AddTsqrApiDefaults extension shall register a scoped ITenantContext.
- REQ-7 (unwanted): If the value for a CommunityId is zero or negative, then the CommunityId factory shall return a failure result with a ValidationError.
