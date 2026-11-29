using System.Net;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

namespace TSQR.Common.WebApi.Tests;

public class OpenApiTests
{
    private static readonly Version MinimumOpenApiVersion = new(2, 7, 5);

    [Fact]
    public async Task OpenApiDocument_IsServedAsJson_WhenMapped()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Services.AddOpenApi();

        await using var app = builder.Build();
        app.MapOpenApi();
        await app.StartAsync();

        try
        {
            var address = app.Services.GetRequiredService<IServer>()
                .Features.Get<IServerAddressesFeature>()!
                .Addresses.First();

            using var client = new HttpClient { BaseAddress = new Uri(address) };
            using var response = await client.GetAsync("/openapi/v1.json");
            var body = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var document = JsonDocument.Parse(body);
            Assert.True(document.RootElement.TryGetProperty("openapi", out _), body);
        }
        finally
        {
            await app.StopAsync();
        }
    }

    [Fact]
    public void MicrosoftOpenApi_LoadedVersion_IsAtLeastPatchedVersion()
    {
        var loadedVersion = typeof(OpenApiDocument).Assembly.GetName().Version;

        Assert.True(
            loadedVersion >= MinimumOpenApiVersion,
            $"Microsoft.OpenApi {loadedVersion} is older than {MinimumOpenApiVersion}.");
    }

    [Fact]
    public void TsqrCommonWebApi_AssemblyVersion_IsPackageVersion141()
    {
        var informationalVersion = typeof(TsqrApiDefaultsOptions).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;

        Assert.NotNull(informationalVersion);
        Assert.Equal("1.4.1", informationalVersion.Split('+')[0]);
    }
}
