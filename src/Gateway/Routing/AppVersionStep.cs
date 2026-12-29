using System.Globalization;
using Platform.Application;
using Platform.Domain;

namespace Platform.Gateway.Routing;

internal sealed class AppVersionStep(RequestDelegate next, ISettings settings, GatewayOptions options)
{
    public const string SystemHeader = "App-System";
    public const string VersionHeader = "App-Version";
    public const string LowestHeader = "App-Lowest-Version";

    private static readonly Dictionary<string, string> _lowest =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["android"] = GatewaySettingKeys.LowestAndroid,
            ["ios"] = GatewaySettingKeys.LowestIos,
        };

    public async Task InvokeAsync(HttpContext context)
    {
        var system = context.Request.Headers[SystemHeader].ToString();
        var given = context.Request.Headers[VersionHeader].ToString();

        if (system.Length == 0 && given.Length == 0)
        {
            await next(context);
            return;
        }

        if (!_lowest.TryGetValue(system, out var key) || !TryRead(given, out var version))
        {
            await context.RefuseAsync(new Error(RequestErrorCodes.WrongFormat, ErrorKind.Invalid, VersionHeader));
            return;
        }

        var values = await settings.ReadAsync(context.RequestAborted);

        if (TryRead(values.Text(key), out var lowest) && version < lowest)
        {
            if (options.PathsForOldApps.Any(path => context.Request.Path.StartsWithSegments(path)))
            {
                context.Response.Headers[LowestHeader] = lowest.ToString();
                await next(context);
                return;
            }

            await context.RefuseAsync(
                new Error(
                    RequestErrorCodes.UpdateApp,
                    ErrorKind.Invalid,
                    details: new Dictionary<string, object> { ["lowest"] = lowest.ToString() }),
                StatusCodes.Status426UpgradeRequired);
            return;
        }

        await next(context);
    }

    private static bool TryRead(string text, out Version version)
    {
        var numbers = text.Split('-', '+')[0].Split('.');
        version = new Version();

        if (numbers.Length != 3 || !numbers.All(number => int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out _)))
        {
            return false;
        }

        version = Version.Parse(string.Join('.', numbers));
        return true;
    }
}
