using Platform.Application;
using Platform.Domain;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Trips;

public sealed record ReadTripFacts(Guid TripId, Guid AccountId) : IQuery<Trip>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class ReadTripFactsHandler(ITripStore trips) : IRequestHandler<ReadTripFacts, Trip>
{
    public async Task<Result<Trip>> HandleAsync(ReadTripFacts request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.AccountId != Guid.Empty
            && await trips.FindAsync(new TripId(request.TripId), cancellationToken) is { } trip
            && (trip.CustomerId == request.AccountId || trip.RiderId == request.AccountId)
                ? trip
                : new Error(TripErrorCodes.Unknown, ErrorKind.NotFound, "tripId");
    }
}
