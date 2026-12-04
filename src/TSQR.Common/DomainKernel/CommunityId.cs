using System.Globalization;
using TSQR.Common.Errors;
using TSQR.Common.Results;

namespace TSQR.Common.DomainKernel;

/// <summary>
/// Identifies the community that owns the data of a tenant.
/// </summary>
public sealed class CommunityId : ValueObject, IIntegerId
{
    private CommunityId(int value) => Value = value;

    public int Value { get; }

    public static Result<CommunityId> Create(int value) =>
        value <= 0
            ? new ValidationError("CommunityId.Invalid", "Community id must be greater than zero.")
            : new CommunityId(value);

    public static CommunityId Rehydrate(int value) => new(value);

    public static bool TryParse(string? value, out CommunityId? communityId)
    {
        communityId = null;
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) || parsed <= 0)
            return false;

        communityId = new CommunityId(parsed);
        return true;
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Value;
    }

    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
