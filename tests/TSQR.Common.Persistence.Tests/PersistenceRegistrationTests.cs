using Microsoft.Extensions.DependencyInjection;
using TSQR.Common.Messaging;
using TSQR.Common.Persistence;

namespace TSQR.Common.Persistence.Tests;

public class PersistenceRegistrationTests
{
    private const string ConnectionString = "Host=localhost;Database=unused;Username=u;Password=p";

    private static ServiceCollection Register()
    {
        var services = new ServiceCollection();
        services.AddTsqrPersistence(ConnectionString);
        return services;
    }

    [Fact]
    public void ConnectionFactory_IsSingletonRegisteredByFactoryMethod()
    {
        var descriptor = Assert.Single(Register(), d => d.ServiceType == typeof(IDbConnectionFactory));

        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
        Assert.NotNull(descriptor.ImplementationFactory);
        Assert.Null(descriptor.ImplementationInstance);
    }

    [Fact]
    public async Task UnitOfWorkSessionAndInboxUnitOfWork_ResolveToSameScopedInstance()
    {
        await using var provider = Register().BuildServiceProvider();

        await using var first = provider.CreateAsyncScope();
        var uow = first.ServiceProvider.GetRequiredService<IUnitOfWork>();
        Assert.IsType<DapperUnitOfWork>(uow);
        Assert.Same(uow, first.ServiceProvider.GetRequiredService<IDbSession>());
        Assert.Same(uow, first.ServiceProvider.GetRequiredService<IInboxUnitOfWork>());
        Assert.Same(uow, first.ServiceProvider.GetRequiredService<DapperUnitOfWork>());

        await using var second = provider.CreateAsyncScope();
        Assert.NotSame(uow, second.ServiceProvider.GetRequiredService<IUnitOfWork>());
    }

    [Fact]
    public async Task DisposingProvider_DisposesDataSource()
    {
        var provider = Register().BuildServiceProvider();
        var factory = provider.GetRequiredService<IDbConnectionFactory>();

        await provider.DisposeAsync();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => factory.OpenConnectionAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankConnectionString_ThrowsArgumentException(string? connectionString)
    {
        Assert.ThrowsAny<ArgumentException>(() => new ServiceCollection().AddTsqrPersistence(connectionString!));
    }
}
