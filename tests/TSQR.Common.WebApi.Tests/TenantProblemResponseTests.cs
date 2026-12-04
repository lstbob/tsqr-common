using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using TSQR.Common.Exceptions;
using TSQR.Common.WebApi.Correlation;
using TSQR.Common.WebApi.Tenancy;

namespace TSQR.Common.WebApi.Tests;

public class TenantProblemResponseTests
{
    [Fact]
    public async Task A_missing_claim_gives_a_403_problem_response()
    {
        var (context, body) = NewContext();

        var handled = await Handler().TryHandleAsync(
            context, new TenantClaimException(TenantClaimFailure.Missing), CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(403, context.Response.StatusCode);
        Assert.StartsWith("application/problem+json", context.Response.ContentType);
        using var json = JsonDocument.Parse(ReadBody(body));
        Assert.Equal("Forbidden", json.RootElement.GetProperty("title").GetString());
        Assert.Equal("A valid community_id claim is required.", json.RootElement.GetProperty("detail").GetString());
        Assert.Equal(403, json.RootElement.GetProperty("status").GetInt32());
        Assert.True(json.RootElement.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task The_403_response_carries_the_correlation_id_and_not_the_claim_value()
    {
        var (context, body) = NewContext();
        context.Items[TsqrCorrelation.ItemKey] = "corr-1";
        var tenantContext = ContextWithClaim("abc");

        var exception = Assert.Throws<TenantClaimException>(() => tenantContext.CommunityId);
        await Handler().TryHandleAsync(context, exception, CancellationToken.None);

        var text = ReadBody(body);
        using var json = JsonDocument.Parse(text);
        Assert.Equal("corr-1", json.RootElement.GetProperty("correlationId").GetString());
        Assert.DoesNotContain("abc", text);
    }

    [Fact]
    public async Task A_generic_exception_still_gives_500()
    {
        var (context, _) = NewContext();

        await Handler().TryHandleAsync(context, new InvalidOperationException("x"), CancellationToken.None);

        Assert.Equal(500, context.Response.StatusCode);
    }

    [Fact]
    public async Task A_concurrency_exception_still_gives_409()
    {
        var (context, _) = NewContext();

        await Handler().TryHandleAsync(context, new ConflictException(), CancellationToken.None);

        Assert.Equal(409, context.Response.StatusCode);
    }

    private static TsqrExceptionHandler Handler() => new(NullLogger<TsqrExceptionHandler>.Instance);

    private static ITenantContext ContextWithClaim(string value)
    {
        var user = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
            [new System.Security.Claims.Claim("community_id", value)], "test"));
        return new HttpTenantContext(new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user } });
    }

    private static (DefaultHttpContext Context, MemoryStream Body) NewContext()
    {
        var body = new MemoryStream();
        var context = new DefaultHttpContext();
        context.Response.Body = body;
        return (context, body);
    }

    private static string ReadBody(MemoryStream body) => Encoding.UTF8.GetString(body.ToArray());

    private sealed class ConflictException : Exception, IConcurrencyConflictException
    {
        public string EntityName => "Tool";
    }
}
