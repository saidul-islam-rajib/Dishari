using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Platform.Application;
using Platform.Domain;

namespace Platform.ServiceDefaults.Http;

internal sealed partial class FailureHandler(ILogger<FailureHandler> logger) : IExceptionHandler
{
    private const int ClientClosedRequest = 499;

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            httpContext.Response.StatusCode = ClientClosedRequest;
            return true;
        }

        var (status, code) = exception is BadHttpRequestException malformed
            ? (malformed.StatusCode, RequestErrorCodes.Malformed)
            : (StatusCodes.Status500InternalServerError, RequestErrorCodes.Unexpected);

        if (status >= StatusCodes.Status500InternalServerError)
        {
            LogFailure(logger, httpContext.Request.Method, httpContext.Features.Get<IExceptionHandlerFeature>()?.Endpoint?.DisplayName, exception);
        }

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(
            ErrorResponse.From([new Error(code, ErrorKind.Invalid)]),
            cancellationToken);
        return true;
    }

    [LoggerMessage(LogLevel.Error, "{Method} {Endpoint} failed")]
    private static partial void LogFailure(ILogger logger, string method, string? endpoint, Exception exception);
}
