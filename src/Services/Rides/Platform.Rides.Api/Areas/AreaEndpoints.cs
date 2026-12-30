using Platform.Rides.Application.Areas;
using Platform.ServiceDefaults.Http;

namespace Platform.Rides.Api.Areas;

internal static class AreaEndpoints
{
    private const string TeamAreas = "/admin/ride-areas";

    public static void MapAreas(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<LookAtServices, IReadOnlyList<ServiceHere>>("/services");
        endpoints.MapQuery<ListAreas, AreasForTeam>(TeamAreas);
        endpoints.MapCommand<SaveArea, AreaForTeam>(HttpMethod.Post, TeamAreas);
        endpoints.MapCommand<PauseArea, AreaForTeam>(HttpMethod.Post, $"{TeamAreas}/pause");
        endpoints.MapCommand<ReopenArea, AreaForTeam>(HttpMethod.Post, $"{TeamAreas}/reopen");
    }
}
