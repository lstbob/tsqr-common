using TSQR.Common.DomainKernel;
using TSQR.Common.Errors;

namespace TSQR.Common.DomainKernel.Tests;

public sealed class CommunityIdTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_community_id_below_one_is_refused_by_the_factory(int value)
    {
        var result = CommunityId.Create(value);

        Assert.True(result.IsFailure);
        Assert.IsType<ValidationError>(result.Error);
    }

    [Fact]
    public void A_positive_number_gives_a_community_id()
    {
        var result = CommunityId.Create(3);

        Assert.True(result.IsSuccess);
        Assert.Equal(3, result.Value.Value);
    }

    [Fact]
    public void Rehydrate_keeps_the_value_without_validation()
    {
        Assert.Equal(9, CommunityId.Rehydrate(9).Value);
        Assert.Equal(0, CommunityId.Rehydrate(0).Value);
    }

    [Fact]
    public void Equality_and_hash_code_use_the_value()
    {
        var first = CommunityId.Rehydrate(5);
        var second = CommunityId.Rehydrate(5);
        var other = CommunityId.Rehydrate(6);

        Assert.Equal(first, second);
        Assert.True(first == second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.NotEqual(first, other);
    }

    [Fact]
    public void Entity_with_a_community_id_is_transient_only_for_non_positive_values()
    {
        Assert.True(new CommunityEntity(CommunityId.Rehydrate(0)).IsTransient());
        Assert.True(new CommunityEntity(CommunityId.Rehydrate(-2)).IsTransient());
        Assert.False(new CommunityEntity(CommunityId.Rehydrate(2)).IsTransient());
    }

    [Theory]
    [InlineData("42", 42)]
    [InlineData("1", 1)]
    public void TryParse_accepts_a_positive_whole_number(string text, int expected)
    {
        Assert.True(CommunityId.TryParse(text, out var id));
        Assert.Equal(expected, id!.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("+5")]
    [InlineData(" 5")]
    [InlineData("4.5")]
    [InlineData("99999999999")]
    public void TryParse_refuses_invalid_input(string? text)
    {
        Assert.False(CommunityId.TryParse(text, out var id));
        Assert.Null(id);
    }

    [Fact]
    public void ToString_returns_the_invariant_digits()
    {
        Assert.Equal("1234", CommunityId.Rehydrate(1234).ToString());
    }

    private sealed class CommunityEntity(CommunityId id) : Entity<CommunityId>(id);
}
