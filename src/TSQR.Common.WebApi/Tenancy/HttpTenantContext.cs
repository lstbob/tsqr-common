using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Http;
using TSQR.Common.DomainKernel;

namespace TSQR.Common.WebApi.Tenancy;

/// <summary>
/// Reads the active community from the community_id claim of the request user.
/// </summary>
public sealed class HttpTenantContext(IHttpContextAccessor accessor) : ITenantContext
{
    public CommunityId CommunityId =>
        Resolve(out var communityId, out var failure)
            ? communityId!
            : throw new TenantClaimException(failure);

    public bool TryGetCommunityId([NotNullWhen(true)] out CommunityId? communityId) =>
        Resolve(out communityId, out _);

    private bool Resolve(out CommunityId? communityId, out TenantClaimFailure failure)
    {
        communityId = null;
        failure = TenantClaimFailure.Missing;

        var values = accessor.HttpContext?.User
            .FindAll(TsqrClaimTypes.CommunityId)
            .Select(claim => claim.Value)
            .Where(value => !string.IsNullOrEmpty(value))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (values is null || values.Count == 0)
            return false;

        failure = TenantClaimFailure.Invalid;
        if (values.Count > 1 || !CommunityId.TryParse(values[0], out var parsed))
            return false;

        communityId = parsed;
        return true;
    }
}
