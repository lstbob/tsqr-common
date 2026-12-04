using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace TSQR.Common.WebApi.Tenancy;

public static class TsqrTenancyExtensions
{
    /// <summary>
    /// Registers the scoped <see cref="ITenantContext"/>.
    /// </summary>
    public static IServiceCollection AddTsqrTenancy(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.TryAddScoped<ITenantContext, HttpTenantContext>();
        return services;
    }
}
