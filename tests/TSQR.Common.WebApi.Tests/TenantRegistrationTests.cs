using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TSQR.Common.WebApi.Tenancy;

namespace TSQR.Common.WebApi.Tests;

public class TenantRegistrationTests
{
    [Fact]
    public void The_API_defaults_register_a_scoped_tenant_context()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development,
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "tsqr-autheo",
            ["Jwt:Audience"] = "tsqr-tool-lib",
            ["Jwt:Key"] = "test-key-at-least-32-characters-long!!",
            ["Jwt:PublicKeys"] = null,
            ["Jwt:PublicKey"] = null,
            ["Jwt:PublicKeyBase64"] = null,
            ["Jwt:PublicKeyPath"] = null,
        });
        builder.AddTsqrApiDefaults(o => o.AddDatabaseHealthCheck = false);

        using var provider = builder.Services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true });
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();

        var a = first.ServiceProvider.GetRequiredService<ITenantContext>();
        var b = second.ServiceProvider.GetRequiredService<ITenantContext>();

        Assert.IsType<HttpTenantContext>(a);
        Assert.NotSame(a, b);
        Assert.Same(a, first.ServiceProvider.GetRequiredService<ITenantContext>());
    }
}
