using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using TSQR.Common.Errors;
using TSQR.Common.Results;
using TSQR.Common.WebApi.Correlation;
using TSQR.Common.WebApi.Results;

namespace TSQR.Common.WebApi.Tests;

public class ResultHttpExtensionsTests
{
    private sealed record CustomError(string Code, string Message) : Error(Code, Message);

    public static TheoryData<Error, int> StatusCases => new()
    {
        { new ValidationError("E.Code", "Some message"), 400 },
        { new UnauthorizedError("E.Code", "Some message"), 401 },
        { new ForbiddenError("E.Code", "Some message"), 403 },
        { new NotFoundError("E.Code", "Some message"), 404 },
        { new ConflictError("E.Code", "Some message"), 409 },
        { new DomainError("E.Code", "Some message"), 422 },
    };

    [Theory]
    [MemberData(nameof(StatusCases))]
    public async Task A_failed_result_maps_the_error_type_to_the_status(Error error, int status)
    {
        var (context, _) = await Execute(Result<int>.Failure(error).ToActionResult());

        Assert.Equal(status, context.Response.StatusCode);
    }

    [Fact]
    public async Task An_unknown_error_gives_a_500_without_its_message()
    {
        var (context, text) = await Execute(Result<int>.Failure(new CustomError("C.Code", "secret detail")).ToActionResult());

        Assert.Equal(500, context.Response.StatusCode);
        Assert.DoesNotContain("secret detail", text);
    }

    [Fact]
    public async Task A_default_result_gives_a_500()
    {
        var (context, _) = await Execute(default(Result<int>).ToActionResult());

        Assert.Equal(500, context.Response.StatusCode);
    }

    [Fact]
    public async Task A_default_result_without_a_value_gives_a_500()
    {
        var (context, _) = await Execute(default(Result).ToActionResult());

        Assert.Equal(500, context.Response.StatusCode);
    }

    [Fact]
    public async Task The_problem_body_follows_rfc_7807()
    {
        var result = Result<int>.Failure(new NotFoundError("Tool.NotFound", "Tool 7 was not found."));

        var (context, text) = await Execute(result.ToActionResult());

        Assert.StartsWith("application/problem+json", context.Response.ContentType);
        using var json = JsonDocument.Parse(text);
        var root = json.RootElement;
        Assert.Equal(404, root.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrEmpty(root.GetProperty("title").GetString()));
        Assert.Equal("Tool 7 was not found.", root.GetProperty("detail").GetString());
        Assert.Equal("Tool.NotFound", root.GetProperty("code").GetString());
    }

    [Fact]
    public async Task The_problem_body_carries_the_trace_and_correlation_ids()
    {
        var result = Result<int>.Failure(new ConflictError("C.Code", "conflict"));

        var (_, text) = await Execute(result.ToActionResult(), correlationId: "corr-1");

        using var json = JsonDocument.Parse(text);
        Assert.True(json.RootElement.TryGetProperty("traceId", out _));
        Assert.Equal("corr-1", json.RootElement.GetProperty("correlationId").GetString());
    }

    [Fact]
    public async Task A_successful_value_gives_200()
    {
        var action = Result<int>.Success(5).ToActionResult();

        var (context, _) = await Execute(action);

        Assert.Equal(200, context.Response.StatusCode);
        var ok = Assert.IsType<OkObjectResult>(action);
        Assert.Equal(5, ok.Value);
    }

    [Fact]
    public async Task A_successful_result_without_a_value_gives_204()
    {
        var (context, _) = await Execute(Result.Success().ToActionResult());

        Assert.Equal(204, context.Response.StatusCode);
    }

    [Fact]
    public async Task A_success_function_chooses_the_success_response()
    {
        var action = Result<int>.Success(5).ToActionResult(v => new ObjectResult(v) { StatusCode = 201 });

        var (context, _) = await Execute(action);

        Assert.Equal(201, context.Response.StatusCode);
    }

    [Fact]
    public async Task A_success_function_does_not_run_for_a_failure()
    {
        var calls = 0;
        var action = Result<int>.Failure(new ConflictError("C.Code", "m"))
            .ToActionResult(v => { calls++; return new OkResult(); });

        var (context, _) = await Execute(action);

        Assert.Equal(409, context.Response.StatusCode);
        Assert.Equal(0, calls);
    }

    private static async Task<(DefaultHttpContext Context, string Text)> Execute(
        IActionResult action, string? correlationId = null)
    {
        var body = new MemoryStream();
        var context = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddLogging().AddMvcCore().Services.BuildServiceProvider(),
        };
        context.Response.Body = body;
        if (correlationId is not null)
        {
            context.Items[TsqrCorrelation.ItemKey] = correlationId;
        }

        await action.ExecuteResultAsync(new ActionContext(context, new Microsoft.AspNetCore.Routing.RouteData(),
            new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor()));

        return (context, Encoding.UTF8.GetString(body.ToArray()));
    }
}
