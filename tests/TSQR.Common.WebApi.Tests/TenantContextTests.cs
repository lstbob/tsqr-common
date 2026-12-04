using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using TSQR.Common.DomainKernel;
using TSQR.Common.WebApi.Tenancy;

namespace TSQR.Common.WebApi.Tests;

public class TenantContextTests
{
    [Fact]
    public void A_valid_claim_gives_the_typed_community_id()
    {
        var context = ContextWith("42");

        Assert.Equal(42, context.CommunityId.Value);
    }

    [Fact]
    public void Two_claims_with_the_same_value_give_the_community_id()
    {
        var context = ContextWith("7", "7");

        Assert.Equal(7, context.CommunityId.Value);
    }

    [Fact]
    public void A_user_without_a_community_id_claim_is_refused()
    {
        var context = ContextWith();

        var exception = Assert.Throws<TenantClaimException>(() => context.CommunityId);
        Assert.Equal(TenantClaimFailure.Missing, exception.Failure);
    }

    [Fact]
    public void A_user_with_an_empty_community_id_claim_is_refused()
    {
        var context = ContextWith("");

        Assert.Throws<TenantClaimException>(() => context.CommunityId);
    }

    [Fact]
    public void A_request_without_an_http_context_is_refused()
    {
        var context = new HttpTenantContext(new HttpContextAccessor { HttpContext = null });

        Assert.Throws<TenantClaimException>(() => context.CommunityId);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("+5")]
    [InlineData(" 5")]
    [InlineData("4.5")]
    [InlineData("99999999999")]
    public void A_claim_that_is_not_a_positive_whole_number_is_refused(string value)
    {
        var context = ContextWith(value);

        var exception = Assert.Throws<TenantClaimException>(() => context.CommunityId);
        Assert.Equal(TenantClaimFailure.Invalid, exception.Failure);
        Assert.DoesNotContain(value, exception.Message);
    }

    [Fact]
    public void A_user_with_two_different_community_id_values_is_refused()
    {
        var context = ContextWith("1", "2");

        var exception = Assert.Throws<TenantClaimException>(() => context.CommunityId);
        Assert.Equal(TenantClaimFailure.Invalid, exception.Failure);
    }

    [Fact]
    public void TryGetCommunityId_returns_true_for_a_valid_claim()
    {
        var context = ContextWith("42");

        Assert.True(context.TryGetCommunityId(out var id));
        Assert.Equal(42, id.Value);
    }

    [Fact]
    public void TryGetCommunityId_returns_false_for_an_invalid_claim()
    {
        var context = ContextWith("abc");

        Assert.False(context.TryGetCommunityId(out _));
    }

    private static ITenantContext ContextWith(params string[] values)
    {
        var claims = values.Select(v => new Claim("community_id", v));
        var user = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user } };
        return new HttpTenantContext(accessor);
    }
}
