namespace TSQR.Common.Errors;

public sealed record ConflictError(string Code, string Message) : Error(Code, Message);
