using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Rides.Application.Trips;
using Platform.Rides.Domain.Routes;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Routes;

public sealed record RoadToCustomer(Place Pickup, Route? Route);

public sealed record FindTripRoad(Guid TripId, Guid RiderId, Place From, Place? To) : IQuery<RoadToCustomer>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class FindTripRoadValidator : AbstractValidator<FindTripRoad>
{
    public FindTripRoadValidator()
    {
        RuleFor(request => request.From).Must(place => place?.IsReal == true).WithErrorCode(RequestErrorCodes.OutOfRange);
        RuleFor(request => request.To).Must(place => place?.IsReal != false).WithErrorCode(RequestErrorCodes.OutOfRange);
    }
}

public sealed class FindTripRoadHandler(ITripStore trips, RouteFinder routes) : IRequestHandler<FindTripRoad, RoadToCustomer>
{
    public async Task<Result<RoadToCustomer>> HandleAsync(FindTripRoad request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await trips.FindAsync(new TripId(request.TripId), cancellationToken) is not { State: TripState.Accepted or TripState.Arrived } trip
            || trip.RiderId != request.RiderId)
        {
            return new Error(RequestErrorCodes.Unknown, ErrorKind.NotFound);
        }

        var pickup = trip.Plan.Pickup();
        var found = await routes.FindAsync([request.From, request.To ?? pickup], trip.Plan.User, cancellationToken);
        return new RoadToCustomer(pickup, found.Succeeded ? found.Value[0] : null);
    }
}
