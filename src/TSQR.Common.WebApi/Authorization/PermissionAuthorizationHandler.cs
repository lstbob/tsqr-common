using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using TSQR.Common.Authorization;

namespace TSQR.Common.WebApi.Authorization;

/// <summary>
/// Resolves a <see cref="PermissionRequirement"/> from explicit
/// <c>permission</c> claims. When a token carries any <c>permission</c> or
/// <c>permissions</c> claim, only those claims decide. Access tokens issued
/// before permission claims existed fall back to the role map, and each
/// fallback evaluation is logged as a warning.
/// </summary>
public sealed class PermissionAuthorizationHandler(ILogger<PermissionAuthorizationHandler> logger)
    : AuthorizationHandler<PermissionRequirement>
{
    private static readonly string[] PermissionClaimTypes = ["permission", "permissions"];

    public PermissionAuthorizationHandler()
        : this(NullLogger<PermissionAuthorizationHandler>.Instance)
    {
    }

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true)
            return Task.CompletedTask;

        if (HasAnyPermissionClaim(context.User))
        {
            if (HasPermissionClaim(context.User, requirement.Permission))
                context.Succeed(requirement);

            return Task.CompletedTask;
        }

        var roles = RoleClaims(context.User).Select(role => role.Value).ToArray();

        logger.LogWarning(
            "Authorizing {Permission} through the static role map fallback for roles {Roles}; the token carries no permission claims",
            requirement.Permission,
            roles);

        if (roles.Any(role => RolePermissions.RoleHasPermission(role, requirement.Permission)))
            context.Succeed(requirement);

        return Task.CompletedTask;
    }

    private static IEnumerable<Claim> PermissionClaims(ClaimsPrincipal user) =>
        PermissionClaimTypes.SelectMany(user.FindAll);

    private static IEnumerable<Claim> RoleClaims(ClaimsPrincipal user) =>
        user.FindAll(ClaimTypes.Role).Concat(user.FindAll("role"));

    private static bool HasAnyPermissionClaim(ClaimsPrincipal user) =>
        PermissionClaims(user).Any();

    private static bool HasPermissionClaim(ClaimsPrincipal user, string permission)
    {
        foreach (var claim in PermissionClaims(user))
        {
            foreach (var value in claim.Value.Split(
                [' ', ',', ';'],
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (string.Equals(value, permission, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }

        return false;
    }
}
