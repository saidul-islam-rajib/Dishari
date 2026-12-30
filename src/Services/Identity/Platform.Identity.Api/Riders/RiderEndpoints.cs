using Platform.Application;
using Platform.Identity.Api.Papers;
using Platform.Identity.Application.Papers;
using Platform.Identity.Application.Riders;
using Platform.ServiceDefaults.Http;

namespace Platform.Identity.Api.Riders;

internal static class RiderEndpoints
{
    private const string Path = "/rider";
    private const string CardPath = "/riders/{id:guid}";
    private const string VehiclePath = $"{Path}/vehicles";

    public static void MapRiders(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadOwnRider, OwnRiderAnswer>(Path);
        endpoints.MapGet(CardPath, async (Guid id, HttpContext context, IDispatcher dispatcher) =>
            (await dispatcher.SendAsync<ReadRiderCard, RiderCard>(new ReadRiderCard(id), context.RequestAborted)).ToResponse());
        endpoints.MapGet($"{CardPath}/face", async (Guid id, HttpContext context, IDispatcher dispatcher) =>
            (await dispatcher.SendAsync<ViewRiderFace, PictureView>(new ViewRiderFace(id), context.RequestAborted)).ToPicture(context));
        endpoints.MapCommand<SaveRider, OwnRider>(HttpMethod.Post, Path);
        endpoints.MapCommand<SendRider, OwnRider>(HttpMethod.Post, $"{Path}/send");
        endpoints.MapCommand<SaveVehicle, OwnRider>(HttpMethod.Post, VehiclePath);
        endpoints.MapCommand<UseVehicle, OwnRider>(HttpMethod.Post, $"{VehiclePath}/use");
        endpoints.MapCommand<RemoveVehicle, OwnRider>(HttpMethod.Post, $"{VehiclePath}/remove");
    }
}
