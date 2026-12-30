using Microsoft.Net.Http.Headers;

namespace Platform.Gateway.Routing;

internal sealed class SafeHeadersStep(RequestDelegate next)
{
    private const string NeverKept = "no-store";
    private const string NeverGuessed = "nosniff";

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.Remove(HeaderNames.Server);
            headers.XContentTypeOptions = NeverGuessed;

            if (context.Request.Path.StartsWithSegments(ProxyRoutes.Prefix) && headers.CacheControl.Count == 0)
            {
                headers.CacheControl = NeverKept;
            }

            return Task.CompletedTask;
        });
        return next(context);
    }
}
