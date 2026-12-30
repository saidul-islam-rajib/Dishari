using Platform.Application;
using Platform.Domain;

namespace Platform.Gateway.Routing;

internal sealed class PauseStep(RequestDelegate next, ISettings settings, GatewayOptions options)
{
    public const string PausedHeader = "App-Paused";

    public async Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Headers.ContainsKey(AppVersionStep.SystemHeader)
            || !(await settings.ReadAsync(context.RequestAborted)).Switch(GatewaySettingKeys.Paused))
        {
            await next(context);
            return;
        }

        context.Response.Headers[PausedHeader] = bool.TrueString;

        if (options.PathsInPause.Any(path => context.Request.Path.StartsWithSegments(path)))
        {
            await next(context);
            return;
        }

        await context.RefuseAsync(new Error(RequestErrorCodes.Paused, ErrorKind.Unavailable));
    }
}
