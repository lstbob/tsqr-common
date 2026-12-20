namespace TSQR.Common.Persistence.Tests;

public class PackagingTests
{
    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "TSQR.Common.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Solution root not found.");
    }

    [Fact]
    public void Solution_ListsPersistenceProjectAndTestProject()
    {
        var slnx = File.ReadAllText(Path.Combine(Root(), "TSQR.Common.slnx"));

        Assert.Contains("src/TSQR.Common.Persistence/TSQR.Common.Persistence.csproj", slnx);
        Assert.Contains("tests/TSQR.Common.Persistence.Tests/TSQR.Common.Persistence.Tests.csproj", slnx);
    }

    [Fact]
    public void PublishWorkflow_TestsAndPacksPersistence()
    {
        var workflow = File.ReadAllText(Path.Combine(Root(), ".github", "workflows", "publish-package.yml"));

        Assert.Contains("dotnet test tests/TSQR.Common.Persistence.Tests/TSQR.Common.Persistence.Tests.csproj -c Release", workflow);
        Assert.Contains("dotnet pack src/TSQR.Common.Persistence/TSQR.Common.Persistence.csproj -c Release -o ./artifacts", workflow);
        Assert.Contains("src/TSQR.Common.Persistence/**", workflow);
        Assert.Contains("tests/TSQR.Common.Persistence.Tests/**", workflow);
    }

    [Fact]
    public void PersistenceProject_HasPackageIdVersionAndReferences()
    {
        var csproj = File.ReadAllText(Path.Combine(Root(), "src", "TSQR.Common.Persistence", "TSQR.Common.Persistence.csproj"));

        Assert.Contains("<PackageId>TSQR.Common.Persistence</PackageId>", csproj);
        Assert.Contains("<Version>1.0.0</Version>", csproj);
        Assert.Contains("<TargetFramework>net10.0</TargetFramework>", csproj);
        Assert.Contains("Include=\"Dapper\"", csproj);
        Assert.Contains("Include=\"Npgsql\"", csproj);
        Assert.Contains("TSQR.Common.csproj", csproj);
    }
}
