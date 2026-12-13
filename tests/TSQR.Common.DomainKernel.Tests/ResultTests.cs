using TSQR.Common.Errors;
using TSQR.Common.Results;

namespace TSQR.Common.DomainKernel.Tests;

public class ResultTests
{
    [Fact]
    public void Reading_the_value_of_a_failed_result_raises_an_invalid_operation_error()
    {
        var result = Result<int>.Failure(new NotFoundError("N.Code", "missing"));

        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void A_default_result_of_t_is_a_failure_with_an_error_that_is_not_none()
    {
        var result = default(Result<int>);

        Assert.True(result.IsFailure);
        Assert.NotNull(result.Error);
        Assert.NotSame(Error.None, result.Error);
    }

    [Fact]
    public void A_default_result_is_a_failure_with_an_error_that_is_not_none()
    {
        var result = default(Result);

        Assert.True(result.IsFailure);
        Assert.NotNull(result.Error);
        Assert.NotSame(Error.None, result.Error);
    }

    [Fact]
    public void Reading_the_value_of_a_default_result_raises_an_invalid_operation_error()
    {
        var result = default(Result<string>);

        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void The_none_error_is_not_a_validation_error()
    {
        Assert.False(Error.None is ValidationError);
    }

    [Fact]
    public void A_failure_with_no_error_raises_an_argument_error()
    {
        Assert.ThrowsAny<ArgumentException>(() => Result<int>.Failure(null!));
        Assert.ThrowsAny<ArgumentException>(() => Result.Failure(null!));
    }

    [Fact]
    public void A_failure_with_the_none_error_raises_an_argument_error()
    {
        Assert.ThrowsAny<ArgumentException>(() => Result<int>.Failure(Error.None));
        Assert.ThrowsAny<ArgumentException>(() => Result.Failure(Error.None));
    }

    [Fact]
    public void New_error_types_carry_a_code_and_a_message()
    {
        Error[] errors =
        [
            new ConflictError("X.Code", "Some message"),
            new ForbiddenError("X.Code", "Some message"),
            new UnauthorizedError("X.Code", "Some message"),
        ];

        foreach (var error in errors)
        {
            Assert.Equal("X.Code", error.Code);
            Assert.Equal("Some message", error.Message);
        }
    }

    [Fact]
    public void Match_calls_the_success_function_for_a_success()
    {
        var result = Result<int>.Success(5);
        var successCalls = 0;
        var failureCalls = 0;

        var output = result.Match(v => { successCalls++; return $"ok{v}"; }, e => { failureCalls++; return "bad"; });

        Assert.Equal("ok5", output);
        Assert.Equal(1, successCalls);
        Assert.Equal(0, failureCalls);
    }

    [Fact]
    public void Match_calls_the_failure_function_for_a_failure()
    {
        var error = new ConflictError("C.Code", "conflict");
        var result = Result<int>.Failure(error);
        var successCalls = 0;
        var failureCalls = 0;

        var output = result.Match(v => { successCalls++; return "ok"; }, e => { failureCalls++; return e.Code; });

        Assert.Equal("C.Code", output);
        Assert.Equal(0, successCalls);
        Assert.Equal(1, failureCalls);
    }

    [Fact]
    public void Match_on_a_result_without_a_value_calls_only_the_function_for_the_state()
    {
        Assert.Equal("ok", Result.Success().Match(() => "ok", e => "bad"));
        Assert.Equal("C.Code", Result.Failure(new ConflictError("C.Code", "m")).Match(() => "ok", e => e.Code));
    }

    [Fact]
    public void Map_changes_the_value_of_a_success()
    {
        var mapped = Result<int>.Success(5).Map(v => v.ToString());

        Assert.True(mapped.IsSuccess);
        Assert.Equal("5", mapped.Value);
    }

    [Fact]
    public void Map_keeps_the_error_of_a_failure()
    {
        var error = new ConflictError("C.Code", "conflict");
        var calls = 0;

        var mapped = Result<int>.Failure(error).Map(v => { calls++; return v.ToString(); });

        Assert.True(mapped.IsFailure);
        Assert.Same(error, mapped.Error);
        Assert.Equal(0, calls);
    }

    [Fact]
    public void Bind_returns_the_inner_result_of_a_success()
    {
        var error = new ForbiddenError("F.Code", "forbidden");

        var bound = Result<int>.Success(5).Bind(v => Result<string>.Failure(error));

        Assert.True(bound.IsFailure);
        Assert.Same(error, bound.Error);
    }

    [Fact]
    public void Bind_keeps_the_error_of_a_failure()
    {
        var error = new ConflictError("C.Code", "conflict");
        var calls = 0;

        var bound = Result<int>.Failure(error).Bind(v => { calls++; return Result<string>.Success("x"); });

        Assert.True(bound.IsFailure);
        Assert.Same(error, bound.Error);
        Assert.Equal(0, calls);
    }

    [Fact]
    public void Map_and_Bind_on_a_result_without_a_value_follow_the_state()
    {
        var error = new ConflictError("C.Code", "conflict");

        Assert.Equal(7, Result.Success().Map(() => 7).Value);
        Assert.Same(error, Result.Failure(error).Map(() => 7).Error);
        Assert.True(Result.Success().Bind(() => Result.Success()).IsSuccess);
        Assert.Same(error, Result.Failure(error).Bind(() => Result.Success()).Error);
    }
}
