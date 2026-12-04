using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace TSQR.Common.WebApi.Tests;

public class ForwardedHeadersTests
{
    [Fact]
    public async Task TwoClientsBehindTrustedGateway_GetSeparateRateLimitBuckets()
    {
        await using var host = await StartAsync(
            options => options.TrustedProxyNetworks.Add("127.0.0.0/8"));

        Assert.Equal(HttpStatusCode.OK, await host.PingAsync("203.0.113.1"));
        Assert.Equal(HttpStatusCode.OK, await host.PingAsync("203.0.113.2"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await host.PingAsync("203.0.113.1"));
    }

    [Fact]
    public async Task SpoofedForwardedHeaderFromUnknownPeer_IsIgnored()
    {
        await using var host = await StartAsync(
            options => options.TrustedProxyNetworks.Add("10.0.0.0/8"));

        Assert.Equal(HttpStatusCode.OK, await host.PingAsync("203.0.113.1"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await host.PingAsync("203.0.113.2"));
    }

    [Fact]
    public async Task NoTrustedNetwork_TrustsNoPeerIncludingLoopback()
    {
        await using var host = await StartAsync();

        Assert.Equal(HttpStatusCode.OK, await host.PingAsync("203.0.113.1"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await host.PingAsync("203.0.113.2"));
    }

    [Fact]
    public async Task ConfigurationKey_AddsTrustedNetworks()
    {
        await using var host = await StartAsync(
            configuration: new Dictionary<string, string?>
            {
                ["ForwardedHeaders:TrustedNetworks"] = "10.0.0.0/8;127.0.0.0/8",
            });

        Assert.Equal(HttpStatusCode.OK, await host.PingAsync("203.0.113.1"));
        Assert.Equal(HttpStatusCode.OK, await host.PingAsync("203.0.113.2"));
    }

    [Fact]
    public async Task ConfigurationKey_IsAddedToOptionNetworks()
    {
        await using var host = await StartAsync(
            options => options.TrustedProxyNetworks.Add("10.0.0.0/8"),
            new Dictionary<string, string?>
            {
                ["ForwardedHeaders:TrustedNetworks"] = "127.0.0.0/8",
            });

        Assert.Equal(HttpStatusCode.OK, await host.PingAsync("203.0.113.1"));
        Assert.Equal(HttpStatusCode.OK, await host.PingAsync("203.0.113.2"));
    }

    [Fact]
    public void InvalidNetwork_StopsStartupWithInvalidOperationExceptionNamingValue()
    {
        var builder = CreateBuilder(null);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            builder.AddTsqrApiDefaults(options =>
            {
                options.AddDatabaseHealthCheck = false;
                options.EnableOpenTelemetry = false;
                options.EnableOpenApi = false;
                options.TrustedProxyNetworks.Add("not-a-network");
            }));

        Assert.Contains("not-a-network", exception.Message);
    }

    private static WebApplicationBuilder CreateBuilder(Dictionary<string, string?>? configuration)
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
        if (configuration is not null)
        {
            builder.Configuration.AddInMemoryCollection(configuration);
        }

        return builder;
    }

    private static async Task<TestHost> StartAsync(
        Action<TsqrApiDefaultsOptions>? configure = null,
        Dictionary<string, string?>? configuration = null)
    {
        var builder = CreateBuilder(configuration);
        builder.AddTsqrApiDefaults(options =>
        {
            options.AddDatabaseHealthCheck = false;
            options.EnableOpenTelemetry = false;
            options.EnableOpenApi = false;
            options.RateLimitPermitLimit = 1;
            options.RateLimitWindow = TimeSpan.FromHours(1);
            configure?.Invoke(options);
        });

        var app = builder.Build();
        app.UseTsqrApiDefaults();
        app.MapGet("/ping", () => "pong").AllowAnonymous();
        await app.StartAsync();

        var address = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.First();
        return new TestHost(app, new HttpClient { BaseAddress = new Uri(address) });
    }

    private sealed class TestHost(WebApplication app, HttpClient client) : IAsyncDisposable
    {
        public async Task<HttpStatusCode> PingAsync(string forwardedFor)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/ping");
            request.Headers.Add("X-Forwarded-For", forwardedFor);
            using var response = await client.SendAsync(request);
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
