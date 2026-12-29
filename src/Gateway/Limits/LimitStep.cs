using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Microsoft.Net.Http.Headers;
using Platform.Application;
using Platform.Domain;
using Platform.Gateway.Routing;
using Platform.ServiceDefaults.Http;

namespace Platform.Gateway.Limits;

internal sealed class LimitStep(RequestDelegate next, IRequestCounter counter, ISettings settings, TimeProvider clock)
{
    private const int SharedAddressBits = 64;

    public async Task InvokeAsync(HttpContext context)
    {
        var values = await settings.ReadAsync(context.RequestAborted);
        var length = values.Seconds(GatewaySettingKeys.WindowSeconds);
        var now = clock.GetUtcNow().UtcTicks;
        var session = context.User.FindFirst(RequestUser.SessionClaim)?.Value;
        var (sender, limit) = session is null
            ? ($"address:{ReadAddress(context.Connection.RemoteIpAddress)}", GatewaySettingKeys.GuestRequests)
            : ($"phone:{session}", GatewaySettingKeys.PhoneRequests);

        if (await counter.CountAsync(now / length.Ticks, length, sender) <= values.WholeNumber(limit))
        {
            await next(context);
            return;
        }

        var seconds = (int)Math.Ceiling(TimeSpan.FromTicks(length.Ticks - (now % length.Ticks)).TotalSeconds);
        context.Response.Headers[HeaderNames.RetryAfter] = seconds.ToString(CultureInfo.InvariantCulture);
        await context.RefuseAsync(new Error(
            RequestErrorCodes.TooMany,
            ErrorKind.Limited,
            details: new Dictionary<string, object> { ["seconds"] = seconds }));
    }

    internal static string ReadAddress(IPAddress? address)
    {
        if (address is null)
        {
            return string.Empty;
        }

        var plain = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        return plain.AddressFamily == AddressFamily.InterNetworkV6
            ? Convert.ToHexStringLower(plain.GetAddressBytes().AsSpan(0, SharedAddressBits / 8))
            : plain.ToString();
    }
}
