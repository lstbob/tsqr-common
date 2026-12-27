using Microsoft.AspNetCore.Hosting;
using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace TSQR.Common.WebApi.Tests;

public class FileSecretsTests
{
    private static WebApplicationBuilder NewBuilder() =>
        WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });

    private sealed class TempDir : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tsqr-secrets-" + Guid.NewGuid().ToString("N"));

        public TempDir() => Directory.CreateDirectory(Path);

        public void Write(string name, string content) =>
            File.WriteAllBytes(System.IO.Path.Combine(Path, name), System.Text.Encoding.UTF8.GetBytes(content));

        public void Dispose()
        {
            try { Directory.Delete(Path, true); } catch (IOException) { }
        }
    }

    private sealed class EnvVar : IDisposable
    {
        private readonly string _name;
        private readonly string? _old;

        public EnvVar(string name, string? value)
        {
            _name = name;
            _old = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, value);
        }

        public void Dispose() => Environment.SetEnvironmentVariable(_name, _old);
    }

    private static string Unique(string prefix) => prefix + Guid.NewGuid().ToString("N");

    [Fact]
    public void The_file_name_gives_the_setting_name()
    {
        using var dir = new TempDir();
        dir.Write("Email__SmtpPassword", "dummy-smtp-value");
        var builder = NewBuilder();

        builder.AddTsqrFileSecrets(dir.Path);

        Assert.Equal("dummy-smtp-value", builder.Configuration["Email:SmtpPassword"]);
    }

    [Fact]
    public void A_value_in_a_file_wins_over_an_environment_variable()
    {
        var name = Unique("Dummy");
        using var dir = new TempDir();
        dir.Write(name + "__Token", "dummy-file-value");
        using var env = new EnvVar(name + "__Token", "dummy-env-value");
        var builder = NewBuilder();

        builder.AddTsqrFileSecrets(dir.Path);

        Assert.Equal("dummy-file-value", builder.Configuration[name + ":Token"]);
    }

    [Fact]
    public void A_value_in_a_file_wins_over_an_empty_environment_variable()
    {
        var name = Unique("Dummy");
        using var dir = new TempDir();
        dir.Write(name + "__Token", "dummy-file-value");
        using var env = new EnvVar(name + "__Token", "");
        var builder = NewBuilder();

        builder.AddTsqrFileSecrets(dir.Path);

        Assert.Equal("dummy-file-value", builder.Configuration[name + ":Token"]);
    }

    [Theory]
    [InlineData("dummy-value\n", "dummy-value")]
    [InlineData("dummy-value\r\n", "dummy-value")]
    [InlineData("dummy-value\n\n", "dummy-value\n")]
    [InlineData("dummy-value", "dummy-value")]
    public void One_line_break_at_the_end_of_the_file_is_not_part_of_the_value(string content, string expected)
    {
        using var dir = new TempDir();
        dir.Write("Dummy__Token", content);
        var builder = NewBuilder();

        builder.AddTsqrFileSecrets(dir.Path);

        Assert.Equal(expected, builder.Configuration["Dummy:Token"]);
    }

    [Fact]
    public void A_missing_folder_does_not_stop_the_service()
    {
        var key = Unique("Dummy") + ":Other";
        var builder = NewBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { [key] = "dummy-other-value" });
        var missing = Path.Combine(Path.GetTempPath(), "tsqr-missing-" + Guid.NewGuid().ToString("N"));

        var ex = Record.Exception(() => builder.AddTsqrFileSecrets(missing));

        Assert.Null(ex);
        Assert.Equal("dummy-other-value", builder.Configuration[key]);
    }

    [Fact]
    public void A_file_that_cannot_be_read_stops_the_service()
    {
        using var dir = new TempDir();
        var file = Path.Combine(dir.Path, "Dummy__Token");
        File.WriteAllText(file, "dummy-locked-value");
        using var locked = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var builder = NewBuilder();

        Assert.ThrowsAny<Exception>(() => builder.AddTsqrFileSecrets(dir.Path));
    }

    private sealed class CapturingProvider : ILoggerProvider
    {
        public List<string> Messages { get; } = new();

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(this);

        public void Dispose() { }

        private sealed class CapturingLogger(CapturingProvider owner) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                lock (owner.Messages)
                {
                    owner.Messages.Add(formatter(state, exception));
                    if (exception is not null)
                    {
                        owner.Messages.Add(exception.ToString());
                    }
                }
            }
        }
    }

    [Fact]
    public async Task No_log_message_or_error_message_contains_a_secret_value()
    {
        using var dir = new TempDir();
        dir.Write("Dummy__Token", "dummy-secret-value");
        var provider = new CapturingProvider();
        var builder = NewBuilder();
        builder.Logging.AddProvider(provider);
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        builder.AddTsqrFileSecrets(dir.Path);
        await using var app = builder.Build();
        await app.StartAsync();
        await app.StopAsync();

        Assert.Equal("dummy-secret-value", app.Configuration["Dummy:Token"]);
        Assert.NotEmpty(provider.Messages);
        Assert.DoesNotContain(provider.Messages, m => m.Contains("dummy-secret-value"));
    }

    [Fact]
    public void The_error_for_an_unreadable_file_does_not_contain_the_value()
    {
        using var dir = new TempDir();
        var file = Path.Combine(dir.Path, "Dummy__Token");
        File.WriteAllText(file, "dummy-locked-value");
        using var locked = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var builder = NewBuilder();

        var ex = Assert.ThrowsAny<Exception>(() => builder.AddTsqrFileSecrets(dir.Path));

        Assert.DoesNotContain("dummy-locked-value", ex.ToString());
    }

    [Fact]
    public void The_default_folder_is_run_secrets()
    {
        var method = typeof(TsqrFileSecretsExtensions).GetMethod("AddTsqrFileSecrets");

        Assert.NotNull(method);
        var parameter = method!.GetParameters().Single(p => p.Name == "directory");
        Assert.True(parameter.HasDefaultValue);
        Assert.Equal("/run/secrets", parameter.DefaultValue);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void An_empty_folder_name_is_rejected(string? folder)
    {
        var builder = NewBuilder();

        Assert.IsAssignableFrom<ArgumentException>(
            Record.Exception(() => builder.AddTsqrFileSecrets(folder!)));
    }

    [Fact]
    public void A_null_builder_is_rejected()
    {
        Assert.Throws<ArgumentNullException>(() => TsqrFileSecretsExtensions.AddTsqrFileSecrets(null!, "/tmp"));
    }

    [Fact]
    public void The_package_version_is_increased()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "TSQR.Common.slnx")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        var csproj = File.ReadAllText(Path.Combine(dir!.FullName, "src", "TSQR.Common.WebApi", "TSQR.Common.WebApi.csproj"));

        Assert.Contains("<Version>1.7.0</Version>", csproj);
    }
}
