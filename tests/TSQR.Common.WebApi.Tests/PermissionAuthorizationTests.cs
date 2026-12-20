using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;
using TSQR.Common.Authorization;
using TSQR.Common.WebApi.Authorization;

namespace TSQR.Common.WebApi.Tests;

public class PermissionAuthorizationTests
{
    [Theory]
    [InlineData("Admin", Permissions.UsersManage)]
    [InlineData("Admin", Permissions.GeographyManage)]
    [InlineData("LocationCoordinator", Permissions.MembersRegister)]
    [InlineData("LocationCoordinator", Permissions.CommunitiesManage)]
    [InlineData("LocationCoordinator", Permissions.SoupKitchenManage)]
    [InlineData("Admin", Permissions.SoupKitchenManage)]
    [InlineData("Repairman", Permissions.ToolsOperate)]
    [InlineData("Regular", Permissions.ReservationsSelfService)]
    [InlineData("Regular", Permissions.ToolsBorrow)]
    [InlineData("Repairman", Permissions.ToolsBorrow)]
    [InlineData("LocationCoordinator", Permissions.ToolsBorrow)]
    [InlineData("Admin", Permissions.ToolsBorrow)]
    public async Task RoleFallback_GrantsKnownPermission(string role, string permission)
    {
        var context = CreateContext(role, permission);

        await new PermissionAuthorizationHandler().HandleAsync(context);

        Assert.True(context.HasSucceeded);
    }

    [Theory]
    [InlineData("Regular", Permissions.ToolsManage)]
    [InlineData("Repairman", Permissions.MembersManage)]
    [InlineData("LocationCoordinator", Permissions.UsersManage)]
    [InlineData("Repairman", Permissions.SoupKitchenManage)]
    [InlineData("Regular", Permissions.SoupKitchenManage)]
    [InlineData("Regular", Permissions.ToolsOperate)]
    public async Task RoleFallback_RejectsUnknownPermission(string role, string permission)
    {
        var context = CreateContext(role, permission);

        await new PermissionAuthorizationHandler().HandleAsync(context);

        Assert.False(context.HasSucceeded);
    }

    [Fact]
    public async Task ExplicitPermissionClaim_OverridesRoleMap()
    {
        var context = CreateContext(
            role: "Regular",
            permission: Permissions.ToolsManage,
            permissionClaims: [Permissions.ToolsManage]);

        await new PermissionAuthorizationHandler().HandleAsync(context);

        Assert.True(context.HasSucceeded);
    }

    [Fact]
    public async Task UnauthenticatedPrincipal_IsRejected()
    {
        var requirement = new PermissionRequirement(Permissions.UsersManage);
        var user = new ClaimsPrincipal(new ClaimsIdentity());
        var context = new AuthorizationHandlerContext([requirement], user, resource: null);

        await new PermissionAuthorizationHandler().HandleAsync(context);

        Assert.False(context.HasSucceeded);
    }

    [Fact]
    public async Task ExplicitPermissions_WithoutRequired_AreDeniedEvenIfRoleMapGrants()
    {
        var logger = new CapturingLogger();
        var context = CreateContext(
            roles: ["LocationCoordinator"],
            permission: Permissions.CommunitiesManage,
            new Claim("permission", Permissions.MembersRegister),
            new Claim("permission", Permissions.ToolsManage));

        await new PermissionAuthorizationHandler(logger).HandleAsync(context);

        Assert.False(context.HasSucceeded);
        Assert.Empty(logger.Warnings);
    }

    [Fact]
    public async Task ExplicitPermissions_WithRequired_Succeed()
    {
        var logger = new CapturingLogger();
        var context = CreateContext(
            roles: ["LocationCoordinator"],
            permission: Permissions.CommunitiesManage,
            new Claim("permission", Permissions.CommunitiesManage));

        await new PermissionAuthorizationHandler(logger).HandleAsync(context);

        Assert.True(context.HasSucceeded);
        Assert.Empty(logger.Warnings);
    }

    [Fact]
    public async Task ExplicitPermissionsClaimType_Plural_DisablesRoleMap()
    {
        var logger = new CapturingLogger();
        var context = CreateContext(
            roles: ["Admin"],
            permission: Permissions.UsersManage,
            new Claim("permissions", $"{Permissions.MembersRegister} {Permissions.ToolsManage}"));

        await new PermissionAuthorizationHandler(logger).HandleAsync(context);

        Assert.False(context.HasSucceeded);
    }

    [Fact]
    public async Task EmptyPermissionClaim_DisablesRoleMap()
    {
        var logger = new CapturingLogger();
        var context = CreateContext(
            roles: ["Admin"],
            permission: Permissions.UsersManage,
            new Claim("permission", string.Empty));

        await new PermissionAuthorizationHandler(logger).HandleAsync(context);

        Assert.False(context.HasSucceeded);
    }

    [Theory]
    [InlineData("permission", Permissions.CommunitiesManage, true)]
    [InlineData("permission", Permissions.MembersRegister, false)]
    [InlineData("permissions", Permissions.CommunitiesManage, true)]
    [InlineData("permissions", Permissions.MembersRegister, false)]
    public async Task ExplicitPermissions_DoNotLogFallbackWarning(
        string claimType,
        string claimValue,
        bool expectedGranted)
    {
        var logger = new CapturingLogger();
        var context = CreateContext(
            roles: ["LocationCoordinator"],
            permission: Permissions.CommunitiesManage,
            new Claim(claimType, claimValue));

        await new PermissionAuthorizationHandler(logger).HandleAsync(context);

        Assert.Equal(expectedGranted, context.HasSucceeded);
        Assert.Empty(logger.Warnings);
    }

    [Fact]
    public async Task RoleFallback_WithoutPermissionClaims_LogsWarning()
    {
        var logger = new CapturingLogger();
        var context = CreateContext(
            roles: ["LocationCoordinator"],
            permission: Permissions.CommunitiesManage);

        await new PermissionAuthorizationHandler(logger).HandleAsync(context);

        Assert.True(context.HasSucceeded);
        var warning = Assert.Single(logger.Warnings);
        Assert.Contains(Permissions.CommunitiesManage, warning);
    }

    [Fact]
    public async Task RoleFallback_Denied_LogsWarning()
    {
        var logger = new CapturingLogger();
        var context = CreateContext(
            roles: ["Regular"],
            permission: Permissions.ToolsManage);

        await new PermissionAuthorizationHandler(logger).HandleAsync(context);

        Assert.False(context.HasSucceeded);
        var warning = Assert.Single(logger.Warnings);
        Assert.Contains(Permissions.ToolsManage, warning);
    }

    [Fact]
    public async Task NoRoleAndNoPermissionClaims_IsDenied()
    {
        var logger = new CapturingLogger();
        var context = CreateContext(
            roles: [],
            permission: Permissions.UsersManage);

        await new PermissionAuthorizationHandler(logger).HandleAsync(context);

        Assert.False(context.HasSucceeded);
    }

    [Fact]
    public async Task UnauthenticatedPrincipal_WithLogger_IsRejected()
    {
        var logger = new CapturingLogger();
        var requirement = new PermissionRequirement(Permissions.UsersManage);
        var user = new ClaimsPrincipal(new ClaimsIdentity());
        var context = new AuthorizationHandlerContext([requirement], user, resource: null);

        await new PermissionAuthorizationHandler(logger).HandleAsync(context);

        Assert.False(context.HasSucceeded);
    }

    [Fact]
    public void AdminRole_HasEveryDefinedPermission()
    {
        var permissions = RolePermissions.ForRole("Admin");

        Assert.All(Permissions.All, permission =>
            Assert.Contains(permission, permissions));
    }

    private static AuthorizationHandlerContext CreateContext(
        string role,
        string permission,
        params string[] permissionClaims)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.Role, role),
        };
        claims.AddRange(permissionClaims.Select(value =>
            new Claim("permission", value)));

        var user = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        var requirement = new PermissionRequirement(permission);

        return new AuthorizationHandlerContext([requirement], user, resource: null);
    }

    private static AuthorizationHandlerContext CreateContext(
        string[] roles,
        string permission,
        params Claim[] permissionClaims)
    {
        var claims = roles.Select(role => new Claim(ClaimTypes.Role, role)).ToList();
        claims.AddRange(permissionClaims);

        var user = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        var requirement = new PermissionRequirement(permission);

        return new AuthorizationHandlerContext([requirement], user, resource: null);
    }

    private sealed class CapturingLogger : ILogger<PermissionAuthorizationHandler>
    {
        private readonly List<(LogLevel Level, string Message)> _entries = [];

        public IReadOnlyList<string> Warnings =>
            _entries.Where(entry => entry.Level == LogLevel.Warning)
                .Select(entry => entry.Message)
                .ToList();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            _entries.Add((logLevel, formatter(state, exception)));
        }
    }
}
