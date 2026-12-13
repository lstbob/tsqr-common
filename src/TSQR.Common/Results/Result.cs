using TSQR.Common.Errors;

namespace TSQR.Common.Results;

public readonly struct Result
{
    private readonly Error? _error;

    private Result(bool isSuccess, Error? error)
    {
        IsSuccess = isSuccess;
        _error = error;
    }

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public Error Error => _error ?? (IsSuccess ? Error.None : UnspecifiedError.Instance);

    public static Result Success() => new(true, Error.None);

    public static Result Failure(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        if (ReferenceEquals(error, Error.None))
            throw new ArgumentException("A failure needs a real error.", nameof(error));

        return new(false, error);
    }

    public TOut Match<TOut>(Func<TOut> onSuccess, Func<Error, TOut> onFailure) =>
        IsSuccess ? onSuccess() : onFailure(Error);

    public Result<T> Map<T>(Func<T> map) =>
        IsSuccess ? Result<T>.Success(map()) : Result<T>.Failure(Error);

    public Result Bind(Func<Result> bind) =>
        IsSuccess ? bind() : this;

    public static implicit operator Result(Error error) => Failure(error);
}
