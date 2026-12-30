using Platform.Application;
using Platform.Dangers;
using Platform.Rides.Application.Routes;
using Platform.Rides.Contracts.Roads;
using Platform.ServiceDefaults.Http;
using Route = Platform.Rides.Domain.Routes.Route;

namespace Platform.Rides.Api.Routes;

internal static class RoadEndpoints
{
    public static void MapRoads(this IEndpointRouteBuilder endpoints)
    {
        var inside = endpoints.MapInside();
        inside.MapPost(RoadPaths.ToCustomer, FindAsync);
        inside.MapPost(RoadPaths.OfRide, ReadAsync);
    }

    private static async Task<IResult> ReadAsync(AskTripRoute ask, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var found = await dispatcher.SendAsync<ReadTripRoute, RouteOfRide>(new ReadTripRoute(ask.TripId, ask.RiderId), cancellationToken);
        return found.Succeeded
            ? TypedResults.Ok(new TripRoute([.. found.Value.Stops.Select(Write)], Write(found.Value.Route)))
            : found.ToResponse();
    }

    private static async Task<IResult> FindAsync(AskTripRoad ask, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var found = await dispatcher.SendAsync<FindTripRoad, RoadToCustomer>(
            new FindTripRoad(ask.TripId, ask.RiderId, Read(ask.From)!, Read(ask.To)), cancellationToken);
        return found.Succeeded
            ? TypedResults.Ok(new TripRoad(
                Write(found.Value.Pickup),
                found.Value.Route is { } route ? Write(route) : null))
            : found.ToResponse();
    }

    private static Place? Read(RoadPoint? point) => point is null ? null : new Place(point.Latitude, point.Longitude);

    private static FoundRoad Write(Route route) => new(route.Metres, route.Seconds, [.. route.Line.Select(Write)]);

    private static RoadPoint Write(Place place) => new(place.Latitude, place.Longitude);
}
