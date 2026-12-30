using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Microsoft.Net.Http.Headers;
using Platform.Application;
using Platform.Domain;
using Platform.Gateway.Routing;

namespace Platform.Gateway.Limits;

internal sealed class RequestLimit(IRequestCounter counter, ISettings settings, TimeProvider clock)
{
    private const int SharedAddressBits = 64;

    public async Task<bool> AllowsAsync(
        HttpContext context, string sender, string limit, Func<SettingValues, TimeSpan> readLength)
    {
        var values = await settings.ReadAsync(context.RequestAborted);
        var length = readLength(values);
        var now = clock.GetUtcNow().UtcTicks;

        if (await counter.CountAsync(now / length.Ticks, length, sender) <= values.WholeNumber(limit))
        {
            return true;
        }

        var seconds = (int)Math.Ceiling(TimeSpan.FromTicks(length.Ticks - (now % length.Ticks)).TotalSeconds);
        context.Response.Headers[HeaderNames.RetryAfter] = seconds.ToString(CultureInfo.InvariantCulture);
        await context.RefuseAsync(new Error(
            RequestErrorCodes.TooMany,
            ErrorKind.Limited,
            details: new Dictionary<string, object> { ["seconds"] = seconds }));
        return false;
    }

    public static PathString ReadPath(HttpContext context) =>
        $"/{string.Join('/', context.Request.Path.Value!.Split('/', StringSplitOptions.RemoveEmptyEntries))}";

    public static string ReadAddress(IPAddress? address)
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
