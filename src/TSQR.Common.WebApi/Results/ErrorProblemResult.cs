using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.AspNetCore.Mvc;
using TSQR.Common.Errors;

namespace TSQR.Common.WebApi.Results;

internal sealed class ErrorProblemResult(Error error, int statusCode) : IActionResult
{
    private const string UnexpectedDetail = "An unexpected error occurred.";

    public Task ExecuteResultAsync(ActionContext context)
    {
        var http = context.HttpContext;
        var detail = statusCode == StatusCodes.Status500InternalServerError ? UnexpectedDetail : error.Message;
        var title = ReasonPhrases.GetReasonPhrase(statusCode);

        return ProblemDetailsWriter.WriteAsync(
            http,
            statusCode,
            title,
            detail,
            $"https://httpstatuses.com/{statusCode}",
            new Dictionary<string, object?> { ["code"] = error.Code },
            http.RequestAborted);
    }
}
