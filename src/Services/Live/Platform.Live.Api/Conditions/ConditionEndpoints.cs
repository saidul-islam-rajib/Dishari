using Platform.Live.Application.Conditions;
using Platform.ServiceDefaults.Http;

namespace Platform.Live.Api.Conditions;

internal static class ConditionEndpoints
{
    private const string Path = "/admin/conditions";

    public static void MapConditions(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ListConditions, IReadOnlyList<ConditionView>>(Path);
        endpoints.MapCommand<SwitchCondition, ConditionView>(HttpMethod.Put, Path);
    }
}
