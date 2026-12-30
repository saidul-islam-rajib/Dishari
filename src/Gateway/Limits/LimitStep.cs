using Platform.Application;
using Platform.ServiceDefaults.Http;

namespace Platform.Gateway.Limits;

internal sealed class LimitStep(RequestDelegate next, RequestLimit requests, GatewayOptions options)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var session = context.User.FindFirst(RequestUser.SessionClaim)?.Value;
        var (sender, limit) = session is null
            ? ($"address:{RequestLimit.ReadAddress(context.Connection.RemoteIpAddress)}", GatewaySettingKeys.GuestRequests)
            : ($"phone:{session}", GatewaySettingKeys.PhoneRequests);

        var path = RequestLimit.ReadPath(context);
        var apart = options.PathsCountedApart.FirstOrDefault(known => path.StartsWithSegments(known));

        if (await requests.AllowsAsync(context, $"{sender}{apart}", limit, values => values.Seconds(GatewaySettingKeys.WindowSeconds)))
        {
            await next(context);
        }
    }
}
