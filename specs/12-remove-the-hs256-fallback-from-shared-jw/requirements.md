# Requirements

- REQ-1 (complex): While the host environment is not Development, if no RSA public key is configured, then the shared JWT validator shall throw an InvalidOperationException at service registration whose message names RS256.
- REQ-2 (unwanted): If the shared JWT validator is registered without a host environment and no RSA public key is configured, then the shared JWT validator shall throw an InvalidOperationException at service registration whose message names RS256.
- REQ-3 (event): When an RSA public key or public key ring is configured, the shared JWT validator shall reject every token that is not signed with RS256.
- REQ-4 (complex): While the host environment is Development, when no RSA public key is configured and a symmetric Jwt:Key of at least 32 characters is configured, the shared JWT validator shall accept HS256 tokens signed with that key.
- REQ-5 (ubiquitous): The shared JWT validator shall receive the host environment from AddTsqrApiDefaults.
- REQ-6 (ubiquitous): The TSQR.Common.WebApi package shall have the version 1.5.0.
