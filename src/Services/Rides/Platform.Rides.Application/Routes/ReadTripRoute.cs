using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Rides.Application.Trips;
using Platform.Rides.Domain.Routes;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Routes;

public sealed record RouteOfRide(IReadOnlyList<Place> Stops, Route Route);

public sealed record ReadTripRoute(Guid TripId, Guid RiderId) : IQuery<RouteOfRide>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class ReadTripRouteHandler(ITripStore trips) : IRequestHandler<ReadTripRoute, RouteOfRide>
{
    public async Task<Result<RouteOfRide>> HandleAsync(ReadTripRoute request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await trips.FindAsync(new TripId(request.TripId), cancellationToken) is { State: TripState.Riding } trip && trip.RiderId == request.RiderId
            ? new RouteOfRide([.. trip.Plan.Stops.Select(stop => stop.Place)], trip.Plan.Route)
            : new Error(RequestErrorCodes.Unknown, ErrorKind.NotFound);
    }
}
