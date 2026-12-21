using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;

namespace TaskTrack.Api.Common.Errors;

/// <summary>Turns exceptions into a ProblemDetails that reveals no internal details.</summary>
internal sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService, ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var status = GetStatusCode(exception);
        Log(exception, status);

        httpContext.Response.StatusCode = status;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = { Status = status, Title = ReasonPhrases.GetReasonPhrase(status) },
        });
    }

    // ASP.NET Core throws BadHttpRequestException for client mistakes, such as a body that is too large.
    private static int GetStatusCode(Exception exception) =>
        exception is BadHttpRequestException badRequest
            ? badRequest.StatusCode
            : StatusCodes.Status500InternalServerError;

    private void Log(Exception exception, int status)
    {
        if (status >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception");
        }
        else
        {
            logger.LogInformation("Bad request rejected with status {StatusCode}: {Reason}", status, exception.Message);
        }
    }
}
