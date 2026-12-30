using Platform.Identity.Application.Riders;
using Platform.ServiceDefaults.Http;

namespace Platform.Identity.Api.Riders;

internal static class RiderEndpoints
{
    private const string Path = "/rider";
    private const string VehiclePath = $"{Path}/vehicles";

    public static void MapRiders(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadOwnRider, OwnRiderAnswer>(Path);
        endpoints.MapCommand<SaveRider, OwnRider>(HttpMethod.Post, Path);
        endpoints.MapCommand<SendRider, OwnRider>(HttpMethod.Post, $"{Path}/send");
        endpoints.MapCommand<SaveVehicle, OwnRider>(HttpMethod.Post, VehiclePath);
        endpoints.MapCommand<UseVehicle, OwnRider>(HttpMethod.Post, $"{VehiclePath}/use");
        endpoints.MapCommand<RemoveVehicle, OwnRider>(HttpMethod.Post, $"{VehiclePath}/remove");
    }
}
