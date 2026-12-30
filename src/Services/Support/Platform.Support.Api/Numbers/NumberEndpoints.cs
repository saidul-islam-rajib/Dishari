using Platform.Domain;
using Platform.ServiceDefaults.Http;
using Platform.Support.Application.Numbers;

namespace Platform.Support.Api.Numbers;

internal static class NumberEndpoints
{
    private const string Path = "/admin/numbers";

    public static void MapNumbers(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadNumbers, IReadOnlyList<EmergencyNumber>>("/numbers");
        endpoints.MapQuery<ListNumbers, IReadOnlyList<NumberForTeam>>(Path);
        endpoints.MapCommand<SaveNumber, NumberForTeam>(HttpMethod.Put, Path);
        endpoints.MapCommand<CheckNumber, NumberForTeam>(HttpMethod.Post, $"{Path}/check");
        endpoints.MapCommand<RemoveNumber, Unit>(HttpMethod.Post, $"{Path}/remove");
    }
}
