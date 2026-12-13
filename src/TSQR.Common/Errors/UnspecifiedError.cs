namespace TSQR.Common.Errors;

internal sealed record UnspecifiedError() : Error("Result.Unspecified", "The result has no error and no value.")
{
    public static readonly UnspecifiedError Instance = new();
}

internal sealed record NoError() : Error(string.Empty, string.Empty);
