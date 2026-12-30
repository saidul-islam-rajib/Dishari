using Platform.Domain;
using Platform.ServiceDefaults.Http;
using Platform.Tracking.Application.Paths;
using Platform.Tracking.Application.Shares;

namespace Platform.Tracking.Api.Shares;

internal static class ShareEndpoints
{
    private const string Path = "/trips/links";

    public static void MapShares(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCommand<ShareTrip, NewShare>(HttpMethod.Post, Path);
        endpoints.MapCommand<StopShare, Unit>(HttpMethod.Post, $"{Path}/stop");
        endpoints.MapCommand<SeeSharedTrip, SharedTrip>(HttpMethod.Post, $"{Path}/see");
        endpoints.MapQuery<ListShares, IReadOnlyList<OwnShare>>("/trips/{id:guid}/links");
        endpoints.MapCommand<OpenTripPath, TripPath>(HttpMethod.Post, "/admin/trips/path");
    }
}
