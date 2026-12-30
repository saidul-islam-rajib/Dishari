using Platform.Application;
using Platform.Dangers;
using Platform.Rides.Application.Routes;
using Platform.Rides.Contracts.Roads;
using Platform.ServiceDefaults.Http;

namespace Platform.Rides.Api.Routes;

internal static class RoadEndpoints
{
    public static void MapRoads(this IEndpointRouteBuilder endpoints) => endpoints.MapInside().MapPost(RoadPaths.ToCustomer, FindAsync);

    private static async Task<IResult> FindAsync(AskTripRoad ask, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var found = await dispatcher.SendAsync<FindTripRoad, RoadToCustomer>(
            new FindTripRoad(ask.TripId, ask.RiderId, Read(ask.From)!, Read(ask.To)), cancellationToken);
        return found.Succeeded
            ? TypedResults.Ok(new TripRoad(
                Write(found.Value.Pickup),
                found.Value.Route is { } route ? new FoundRoad(route.Metres, route.Seconds, [.. route.Line.Select(Write)]) : null))
            : found.ToResponse();
    }

    private static Place? Read(RoadPoint? point) => point is null ? null : new Place(point.Latitude, point.Longitude);

    private static RoadPoint Write(Place place) => new(place.Latitude, place.Longitude);
}
