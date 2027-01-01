using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace TSQR.Common.WebApi.Tests;

public class HealthEndpointTests
{
    private const string UnreachableDatabase =
        "Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x;Timeout=2";

    private const string LivenessPath = "/api/health";
    private const string ReadinessPath = "/api/health/ready";

    [Fact]
    public async Task Liveness_ReturnsOk_WhenDatabaseIsDown()
    {
        await using var host = await StartAsync(databaseDown: true);

        Assert.Equal(HttpStatusCode.OK, await host.GetAsync(LivenessPath));
    }

    [Fact]
    public async Task Readiness_ReturnsServiceUnavailable_WhenDatabaseIsDown()
    {
        await using var host = await StartAsync(databaseDown: true);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, await host.GetAsync(ReadinessPath));
    }

    [Fact]
    public async Task Readiness_ReturnsOk_WhenReadyChecksAreHealthy()
    {
        await using var host = await StartAsync(
            registerChecks: checks => checks.AddCheck(
                "ready-dependency",
                () => HealthCheckResult.Healthy(),
                new[] { "ready" }));

        Assert.Equal(HttpStatusCode.OK, await host.GetAsync(ReadinessPath));
    }

    [Fact]
    public async Task Liveness_IgnoresUnhealthyChecksOfAnyTag()
    {
        await using var host = await StartAsync(
            registerChecks: checks =>
            {
                checks.AddCheck(
                    "custom-dependency",
                    () => HealthCheckResult.Unhealthy(),
                    new[] { "custom" });
                checks.AddCheck(
                    "untagged-dependency",
                    () => HealthCheckResult.Unhealthy());
            });

        Assert.Equal(HttpStatusCode.OK, await host.GetAsync(LivenessPath));
    }

    [Fact]
    public async Task CustomHealthPaths_AreHonoured()
    {
        await using var host = await StartAsync(
            databaseDown: true,
            configure: options =>
            {
                options.HealthPath = "/alive";
                options.ReadyHealthPath = "/ready";
            });

        Assert.Equal(HttpStatusCode.OK, await host.GetAsync("/alive"));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await host.GetAsync("/ready"));
    }

    [Fact]
    public async Task HealthEndpoints_AllowAnonymousAccess()
    {
        await using var host = await StartAsync(databaseDown: true);

        Assert.NotEqual(HttpStatusCode.Unauthorized, await host.GetAsync(LivenessPath));
        Assert.NotEqual(HttpStatusCode.Forbidden, await host.GetAsync(LivenessPath));
        Assert.NotEqual(HttpStatusCode.Unauthorized, await host.GetAsync(ReadinessPath));
        Assert.NotEqual(HttpStatusCode.Forbidden, await host.GetAsync(ReadinessPath));
    }

    private static WebApplicationBuilder CreateBuilder(bool databaseDown)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development,
        });
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, 0));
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
        if (databaseDown)
        {
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = UnreachableDatabase,
            });
        }

        return builder;
    }

    private static async Task<TestHost> StartAsync(
        bool databaseDown = false,
        Action<TsqrApiDefaultsOptions>? configure = null,
        Action<IHealthChecksBuilder>? registerChecks = null)
    {
        var builder = CreateBuilder(databaseDown);
        builder.AddTsqrApiDefaults(options =>
        {
            options.AddDatabaseHealthCheck = databaseDown;
            options.EnableOpenTelemetry = false;
            options.EnableOpenApi = false;
            configure?.Invoke(options);
        });
        registerChecks?.Invoke(builder.Services.AddHealthChecks());

        var app = builder.Build();
        app.UseTsqrApiDefaults();
        await app.StartAsync();

        var address = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.First();
        return new TestHost(app, new HttpClient { BaseAddress = new Uri(address) });
    }

    private sealed class TestHost(WebApplication app, HttpClient client) : IAsyncDisposable
    {
        public async Task<HttpStatusCode> GetAsync(string path)
        {
            using var response = await client.GetAsync(path);
            return response.StatusCode;
        }

        public async ValueTask DisposeAsync()
        {
            client.Dispose();
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }
}
