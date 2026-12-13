namespace TSQR.Common.Errors;

public sealed record UnauthorizedError(string Code, string Message) : Error(Code, Message);
