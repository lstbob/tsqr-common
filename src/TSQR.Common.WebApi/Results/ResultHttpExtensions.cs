using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TSQR.Common.Errors;
using TSQR.Common.Results;

namespace TSQR.Common.WebApi.Results;

public static class ResultHttpExtensions
{
    public static int ToStatusCode(this Error error) => error switch
    {
        ValidationError => StatusCodes.Status400BadRequest,
        UnauthorizedError => StatusCodes.Status401Unauthorized,
        ForbiddenError => StatusCodes.Status403Forbidden,
        NotFoundError => StatusCodes.Status404NotFound,
        ConflictError => StatusCodes.Status409Conflict,
        DomainError => StatusCodes.Status422UnprocessableEntity,
        _ => StatusCodes.Status500InternalServerError,
    };

    public static IActionResult ToActionResult(this Error error) =>
        new ErrorProblemResult(error, error.ToStatusCode());

    public static IActionResult ToActionResult(this Result result) =>
        result.IsSuccess ? new NoContentResult() : result.Error.ToActionResult();

    public static IActionResult ToActionResult<T>(this Result<T> result) =>
        result.ToActionResult(value => new OkObjectResult(value));

    public static IActionResult ToActionResult<T>(this Result<T> result, Func<T, IActionResult> onSuccess) =>
        result.Match(onSuccess, error => error.ToActionResult());
}
