using Platform.Live.Application.Roads;
using Platform.Live.Domain.Roads;
using Platform.ServiceDefaults.Http;

namespace Platform.Live.Api.Roads;

internal static class RoadEndpoints
{
    private const string Path = "/admin/road-lines";

    public static void MapRoads(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ListRoadLines, IReadOnlyList<RoadLineView>>(Path);
        endpoints.MapQuery<ReadLaneScore, LaneScore>($"{Path}/lane-score");
        endpoints.MapCommand<LearnRoads, RoadRideView>(HttpMethod.Post, $"{Path}/learn");
        endpoints.MapCommand<RemoveRoadLine, RoadLineView>(HttpMethod.Post, $"{Path}/remove");
    }
}
