using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using TSQR.Common.Messaging;

namespace TSQR.Common.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    /// <summary>
    /// Registers the connection factory as a singleton and the unit of work as one scoped
    /// instance behind <see cref="IUnitOfWork"/>, <see cref="IDbSession"/> and <see cref="IInboxUnitOfWork"/>.
    /// </summary>
    public static IServiceCollection AddTsqrPersistence(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddSingleton<IDbConnectionFactory>(_ => new NpgsqlConnectionFactory(NpgsqlDataSource.Create(connectionString)));
        services.AddScoped<DapperUnitOfWork>();
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<DapperUnitOfWork>());
        services.AddScoped<IDbSession>(sp => sp.GetRequiredService<DapperUnitOfWork>());
        services.AddScoped<IInboxUnitOfWork>(sp => sp.GetRequiredService<DapperUnitOfWork>());
        return services;
    }
}
