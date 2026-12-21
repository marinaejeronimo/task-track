using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using TaskTrack.Domain.Common;

namespace TaskTrack.Api.Common.Errors;

/// <summary>The only place that decides which HTTP status each kind of error becomes.</summary>
public static class ErrorMapper
{
    private static readonly Dictionary<ErrorType, int> StatusCodesByErrorType = new()
    {
        [ErrorType.Validation] = StatusCodes.Status400BadRequest,
        [ErrorType.Unauthorized] = StatusCodes.Status401Unauthorized,
        [ErrorType.NotFound] = StatusCodes.Status404NotFound,
        [ErrorType.Conflict] = StatusCodes.Status409Conflict,
    };

    public static ProblemDetails ToProblemDetails(this Error error)
    {
        var status = StatusCodesByErrorType.GetValueOrDefault(error.Type, StatusCodes.Status500InternalServerError);

        return new ProblemDetails
        {
            Status = status,
            Title = ReasonPhrases.GetReasonPhrase(status),
            Detail = error.Message,
            Extensions = { ["code"] = error.Code },
        };
    }

    public static ObjectResult ToProblemResult(this Error error)
    {
        var problem = error.ToProblemDetails();
        return new ObjectResult(problem) { StatusCode = problem.Status };
    }
}
