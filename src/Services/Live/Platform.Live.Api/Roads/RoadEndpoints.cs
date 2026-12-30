using Platform.Domain;
using Platform.Live.Application.Roads;
using Platform.Live.Domain.Roads;
using Platform.ServiceDefaults.Http;

namespace Platform.Live.Api.Roads;

internal static class RoadEndpoints
{
    private const string Path = "/admin/road-lines";
    private const string LandmarkPath = "/admin/landmarks";

    public static void MapRoads(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ListRoadLines, IReadOnlyList<RoadLineView>>(Path);
        endpoints.MapQuery<ReadLaneScore, LaneScore>($"{Path}/lane-score");
        endpoints.MapCommand<LearnRoads, RoadRideView>(HttpMethod.Post, $"{Path}/learn");
        endpoints.MapCommand<RemoveRoadLine, RoadLineView>(HttpMethod.Post, $"{Path}/remove");
        endpoints.MapCommand<NameRoadLine, RoadLineView>(HttpMethod.Post, $"{Path}/name");
        endpoints.MapQuery<ListLandmarks, IReadOnlyList<LandmarkView>>(LandmarkPath);
        endpoints.MapCommand<SaveLandmark, LandmarkView>(HttpMethod.Put, LandmarkPath);
        endpoints.MapCommand<RemoveLandmark, Unit>(HttpMethod.Post, $"{LandmarkPath}/remove");
    }
}
