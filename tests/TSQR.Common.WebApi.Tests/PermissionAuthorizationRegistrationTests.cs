using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TSQR.Common.Authorization;
using TSQR.Common.WebApi.Authorization;

namespace TSQR.Common.WebApi.Tests;

public class PermissionAuthorizationRegistrationTests
{
    [Fact]
    public void ApiDefaults_RegisterExactlyOnePermissionAuthorizationHandler()
    {
        var builder = CreateApiBuilder();
        builder.AddTsqrApiDefaults(WithoutDatabase);

        using var provider = builder.Services.BuildServiceProvider();
        var handlers = provider.GetServices<IAuthorizationHandler>();

        Assert.Single(handlers.OfType<PermissionAuthorizationHandler>());
    }

    [Fact]
    public async Task ApiDefaults_HandlerFromContainer_LogsRoleMapFallbackThroughLoggingPipeline()
    {
        var loggerProvider = new CapturingLoggerProvider();
        var builder = CreateApiBuilder();
        builder.AddTsqrApiDefaults(WithoutDatabase);
        builder.Logging.AddProvider(loggerProvider);

        using var provider = builder.Services.BuildServiceProvider();
        var handler = provider.GetServices<IAuthorizationHandler>()
            .OfType<PermissionAuthorizationHandler>()
            .Single();
        var requirement = new PermissionRequirement(Permissions.CommunitiesManage);
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Role, "LocationCoordinator")],
            "test"));
        var context = new AuthorizationHandlerContext([requirement], user, resource: null);

        await handler.HandleAsync(context);

        Assert.True(context.HasSucceeded);
        var warning = Assert.Single(loggerProvider.Entries, entry =>
            entry.Category == typeof(PermissionAuthorizationHandler).FullName
            && entry.Level == LogLevel.Warning);
        Assert.Contains(Permissions.CommunitiesManage, warning.Message);
    }

    private static WebApplicationBuilder CreateApiBuilder()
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
        return builder;
    }

    private static void WithoutDatabase(TsqrApiDefaultsOptions options) =>
        options.AddDatabaseHealthCheck = false;

    private sealed record LogEntry(string Category, LogLevel Level, string Message);

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        private readonly ConcurrentQueue<LogEntry> _entries = new();

        public IReadOnlyList<LogEntry> Entries => _entries.ToList();

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, _entries);

        public void Dispose()
        {
        }

        private sealed class CapturingLogger(string category, ConcurrentQueue<LogEntry> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                entries.Enqueue(new LogEntry(category, logLevel, formatter(state, exception)));
            }
        }
    }
}
