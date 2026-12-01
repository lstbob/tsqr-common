using Microsoft.AspNetCore.Authorization;

namespace TSQR.Common.WebApi.Authorization;

/// <summary>
/// Requires the authenticated principal to hold a named capability. The
/// capability comes from explicit <c>permission</c> claims. Only tokens that
/// carry no permission claims fall back to the role map in
/// <see cref="TSQR.Common.Authorization.RolePermissions"/>.
/// </summary>
public sealed class PermissionRequirement(string permission) : IAuthorizationRequirement
{
    public string Permission { get; } = permission;
}
