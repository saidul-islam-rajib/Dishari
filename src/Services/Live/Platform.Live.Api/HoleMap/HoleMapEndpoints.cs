using Platform.Live.Application.HoleMap;
using Platform.ServiceDefaults.Http;

namespace Platform.Live.Api.HoleMap;

internal static class HoleMapEndpoints
{
    private const string Path = "/hole-map";

    public static void MapHoleMap(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadHoleMap, HoleMapIndex>(Path).WithContentTag();
        endpoints.MapQuery<ReadMapCells, IReadOnlyList<MapCellCopy>>($"{Path}/cells");
    }
}
