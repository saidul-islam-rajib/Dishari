using Platform.Application;
using Platform.Evidence.Application.Rides;
using Platform.ServiceDefaults.Http;

namespace Platform.Evidence.Api.Rides;

internal static class RideEndpoints
{
    public static void MapRides(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCommand<SendRide, RideKept>(HttpMethod.Post, "/rides");
        endpoints.MapQuery<ListOwnRides, Page<RideView>>("/rides");
        endpoints.MapQuery<ReadOwnRide, RideRoute>("/rides/{id:guid}");
    }
}
