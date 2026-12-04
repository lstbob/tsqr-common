using System.Diagnostics;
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
    public void TsqrCommonWebApi_AssemblyVersion_IsPackageVersion151()
    {
        var informationalVersion = typeof(TsqrApiDefaultsOptions).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;

        Assert.NotNull(informationalVersion);
        Assert.Equal("1.5.1", informationalVersion.Split('+')[0]);
    }

    [Fact]
    public async Task VulnerabilityScan_FindsNoVulnerablePackage_WhenTransitivePackagesIncluded()
    {
        var projectPath = FindRepositoryFile(Path.Combine("src", "TSQR.Common.WebApi", "TSQR.Common.WebApi.csproj"));

        using var process = new Process
        {
            StartInfo = new ProcessStartInfo("dotnet")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            },
        };
        process.StartInfo.ArgumentList.Add("list");
        process.StartInfo.ArgumentList.Add(projectPath);
        process.StartInfo.ArgumentList.Add("package");
        process.StartInfo.ArgumentList.Add("--vulnerable");
        process.StartInfo.ArgumentList.Add("--include-transitive");

        process.Start();
        var standardOutput = process.StandardOutput.ReadToEndAsync();
        var standardError = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        var output = await standardOutput + Environment.NewLine + await standardError;
        var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);

        Assert.True(process.ExitCode == 0, output);
        Assert.Contains("vulnerable packages", output);
        Assert.DoesNotContain(lines, line => ContainsWord(line, "High"));
        Assert.DoesNotContain(lines, line => ContainsWord(line, "Critical"));
    }

    private static bool ContainsWord(string line, string word) =>
        line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(word);

    private static string FindRepositoryFile(string relativePath)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, relativePath);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new FileNotFoundException($"{relativePath} was not found above {AppContext.BaseDirectory}.");
    }
}
