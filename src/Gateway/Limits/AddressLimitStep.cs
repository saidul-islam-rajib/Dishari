using Platform.Application;

namespace Platform.Gateway.Limits;

internal sealed class AddressLimitStep(RequestDelegate next, RequestLimit requests, GatewayOptions options)
{
    public async Task InvokeAsync(HttpContext context)
    {
        PathString path = $"/{string.Join('/', context.Request.Path.Value!.Split('/', StringSplitOptions.RemoveEmptyEntries))}";
        var address = RequestLimit.ReadAddress(context.Connection.RemoteIpAddress);

        foreach (var limit in options.AddressLimits.Where(limit => limit.Paths.Any(known => path.StartsWithSegments(known))))
        {
            if (!await requests.AllowsAsync(
                context,
                $"{limit.Setting}:{address}",
                limit.Setting,
                values => TimeSpan.FromMinutes(values.WholeNumber(GatewaySettingKeys.AddressMinutes))))
            {
                return;
            }
        }

        await next(context);
    }
}
