using Platform.Application;
using Platform.Live.Application.RoadLetters;
using Platform.ServiceDefaults.Http;

namespace Platform.Live.Api.RoadLetters;

internal static class RoadLetterEndpoints
{
    private const string Path = "/admin/road-letters";

    public static void MapRoadLetters(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ListRoadLetters, Page<RoadLetterView>>(Path);
        endpoints.MapQuery<ListSeriousHoles, Page<SeriousHole>>($"{Path}/holes");
        endpoints.MapCommand<KeepRoadLetter, RoadLetterView>(HttpMethod.Post, Path);
    }
}
