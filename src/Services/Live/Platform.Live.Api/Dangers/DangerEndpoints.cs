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
        endpoints.MapQuery<ListDangerPoints, IReadOnlyList<DangerPoint>>($"{Path}/points");
        endpoints.MapQuery<ReadDanger, DangerView>($"{Path}/{{id:guid}}");
        endpoints.MapCommand<AddDanger, DangerView>(HttpMethod.Post, Path);
        endpoints.MapCommand<ChangeDanger, DangerView>(HttpMethod.Put, Path);
        endpoints.MapQuery<ReadDangerHistory, Page<DangerChangeView>>($"{Path}/{{id:guid}}/history");
        endpoints.MapQuery<ListRechecks, Page<DangerView>>($"{Path}/rechecks");
        endpoints.MapCommand<RepairDanger, DangerView>(HttpMethod.Post, $"{Path}/repair");
        endpoints.MapCommand<FillDanger, DangerView>(HttpMethod.Post, $"{Path}/fill");
        endpoints.MapCommand<ConfirmDanger, DangerView>(HttpMethod.Post, $"{Path}/confirm");
        endpoints.MapCommand<UndoDangerChange, DangerView>(HttpMethod.Post, $"{Path}/undo");
        endpoints.MapCommand<MergeDangers, DangerView>(HttpMethod.Post, $"{Path}/merge");
        endpoints.MapCommand<SplitDanger, IReadOnlyList<DangerView>>(HttpMethod.Post, $"{Path}/split");
    }
}
