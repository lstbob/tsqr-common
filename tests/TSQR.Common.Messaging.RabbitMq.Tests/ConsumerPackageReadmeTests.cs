namespace TSQR.Common.Messaging.RabbitMq.Tests;

public class ConsumerPackageReadmeTests
{
    private static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "TSQR.Common.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    [Fact]
    public void The_readme_gives_the_inbox_table_and_the_topology_names()
    {
        var packageDir = Path.Combine(RepositoryRoot(), "src", "TSQR.Common.Messaging.RabbitMq");
        var readme = File.ReadAllText(Path.Combine(packageDir, "README.md"));
        var csproj = File.ReadAllText(Path.Combine(packageDir, "TSQR.Common.Messaging.RabbitMq.csproj"));

        Assert.Contains("AddIntegrationEventHandler", readme);
        Assert.Contains("RabbitMq:Consumer", readme);
        Assert.Contains("DeliveryLimit", readme);
        Assert.Contains("PrefetchCount", readme);
        Assert.Contains("integration-events", readme);
        Assert.Contains(".integration-events.dlx", readme);
        Assert.Contains(".integration-events.dlq", readme);
        Assert.Contains("integration_event_inbox", readme);
        Assert.Contains("event_id uuid", readme);
        Assert.Contains("consumer text", readme);
        Assert.Contains("processed_at timestamptz", readme);
        Assert.Contains("primary key (event_id, consumer)", readme);
        Assert.Contains("<PackageReadmeFile>README.md</PackageReadmeFile>", csproj);
        Assert.Contains("README.md", csproj.Replace("<PackageReadmeFile>README.md</PackageReadmeFile>", ""));
    }
}
