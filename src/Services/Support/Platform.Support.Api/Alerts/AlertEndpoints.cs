using Platform.ServiceDefaults.Http;
using Platform.Support.Application.Alerts;

namespace Platform.Support.Api.Alerts;

internal static class AlertEndpoints
{
    private const string Path = "/alerts";

    public static void MapAlerts(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCommand<RaiseAlert, AlertView>(HttpMethod.Post, Path);
        endpoints.MapQuery<ReadOwnAlert, AlertView>($"{Path}/{{id:guid}}");
    }
}
