using System.Diagnostics.CodeAnalysis;
using TSQR.Common.DomainKernel;

namespace TSQR.Common.WebApi.Tenancy;

/// <summary>
/// Gives the active community of the current request.
/// </summary>
public interface ITenantContext
{
    /// <summary>
    /// Gets the community from the signed claim. Throws <see cref="TenantClaimException"/> when the claim is missing or invalid.
    /// </summary>
    CommunityId CommunityId { get; }

    bool TryGetCommunityId([NotNullWhen(true)] out CommunityId? communityId);
}
