namespace TSQR.Common.WebApi.Tenancy;

/// <summary>
/// Thrown when the signed community claim is missing or invalid. The message never holds the claim value.
/// </summary>
public sealed class TenantClaimException(TenantClaimFailure failure)
    : Exception(failure == TenantClaimFailure.Missing
        ? "The community_id claim is missing."
        : "The community_id claim is not a valid community id.")
{
    public TenantClaimFailure Failure { get; } = failure;
}
