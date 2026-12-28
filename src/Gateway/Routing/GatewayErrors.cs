using Platform.Application;
using Platform.Domain;
using Platform.ServiceDefaults.Http;
using Yarp.ReverseProxy.Forwarder;

namespace Platform.Gateway.Routing;

internal static class GatewayErrors
{
    public static Task RefuseAsync(this HttpContext context, Error error, int? status = null) =>
        Results.Json(ErrorResponse.From([error]), statusCode: status ?? ErrorResponse.StatusOf(error.Kind))
            .ExecuteAsync(context);
}

internal sealed class HiddenPathStep(RequestDelegate next, GatewayOptions options)
{
    private const int ServiceSegments = 2;

    public Task InvokeAsync(HttpContext context)
    {
        var segments = context.Request.Path.Value!.Split('/', StringSplitOptions.RemoveEmptyEntries);

        return segments.Length > ServiceSegments
            && options.HiddenPaths.Contains(segments[ServiceSegments], StringComparer.OrdinalIgnoreCase)
                ? context.RefuseAsync(new Error(RequestErrorCodes.Unknown, ErrorKind.NotFound))
                : next(context);
    }
}

internal sealed class ServiceOffStep(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        await next(context);

        if (context.GetForwarderErrorFeature() is not { } problem
            || context.Response.HasStarted
            || context.RequestAborted.IsCancellationRequested)
        {
            return;
        }

        await (IsTooLarge(problem.Exception)
            ? context.RefuseAsync(
                new Error(RequestErrorCodes.TooLong, ErrorKind.Invalid), StatusCodes.Status413PayloadTooLarge)
            : context.RefuseAsync(new Error(RequestErrorCodes.ServiceOff, ErrorKind.Unavailable)));
    }

    private static bool IsTooLarge(Exception? exception) =>
        exception is BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge }
        || (exception?.InnerException is { } inner && IsTooLarge(inner))
        || (exception is AggregateException several && several.InnerExceptions.Any(IsTooLarge));
}
