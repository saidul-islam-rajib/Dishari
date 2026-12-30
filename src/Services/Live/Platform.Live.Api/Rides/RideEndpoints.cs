using Platform.Live.Application.Rides;
using Platform.ServiceDefaults.Http;

namespace Platform.Live.Api.Rides;

internal static class RideEndpoints
{
    public static void MapRides(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCommand<SendRideReport, RideReportReceived>(HttpMethod.Post, "/ride-reports");
        endpoints.MapQuery<ListRideWeeks, IReadOnlyList<RideWeek>>("/admin/ride-weeks");
        endpoints.MapQuery<ReadRideSpeeds, RideSpeeds>("/admin/ride-speeds");
    }
}
