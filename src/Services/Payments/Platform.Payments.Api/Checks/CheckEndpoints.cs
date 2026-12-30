using Platform.Payments.Application.Checks;
using Platform.ServiceDefaults.Http;

namespace Platform.Payments.Api.Checks;

internal static class CheckEndpoints
{
    private const string Path = "/admin/daily-check";

    public static void MapChecks(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadChecks, CheckRoom>(Path);
        endpoints.MapCommand<CloseDifference, CheckRoom>(HttpMethod.Post, $"{Path}/close");
    }
}
