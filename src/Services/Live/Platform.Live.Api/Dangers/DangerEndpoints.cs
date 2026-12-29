using Platform.Application;
using Platform.Live.Application.Dangers;
using Platform.ServiceDefaults.Http;

namespace Platform.Live.Api.Dangers;

internal static class DangerEndpoints
{
    private const string Path = "/admin/dangers";

    public static void MapDangers(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ListDangers, Page<DangerView>>(Path);
        endpoints.MapQuery<ReadDanger, DangerView>($"{Path}/{{id:guid}}");
        endpoints.MapCommand<AddDanger, DangerView>(HttpMethod.Post, Path);
        endpoints.MapCommand<ChangeDanger, DangerView>(HttpMethod.Put, Path);
    }
}
