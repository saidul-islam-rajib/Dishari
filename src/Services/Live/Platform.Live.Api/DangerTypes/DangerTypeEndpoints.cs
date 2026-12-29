using Platform.Live.Application.DangerTypes;
using Platform.ServiceDefaults.Http;

namespace Platform.Live.Api.DangerTypes;

internal static class DangerTypeEndpoints
{
    private const string Path = "/admin/danger-types";
    private const string PublicPath = "/danger-types";

    public static void MapDangerTypes(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadDangerTypes, IReadOnlyList<DangerTypeView>>(PublicPath).WithContentTag();
        endpoints.MapQuery<ListDangerTypes, IReadOnlyList<DangerTypeForTeam>>(Path);
        endpoints.MapCommand<ChangeDangerType, DangerTypeForTeam>(HttpMethod.Put, Path);
    }
}
