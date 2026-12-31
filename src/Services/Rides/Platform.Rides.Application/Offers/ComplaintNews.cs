using Platform.Application;
using Platform.Domain;
using Platform.Rides.Application.Trips;
using Platform.Rides.Domain.Offers;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Offers;

public sealed class ComplaintNews(ITripStore trips, IOfferStore offers, TimeProvider clock)
{
    public async Task KeepApartAsync(Guid tripId, Guid accountId, CancellationToken cancellationToken)
    {
        if (await trips.FindAsync(new TripId(tripId), cancellationToken) is not { } trip
            || trip.OtherOf(accountId) is not { } other
            || other == Guid.Empty)
        {
            return;
        }

        await trips.LockAsync(accountId, cancellationToken);

        if (await offers.FindAvoidanceAsync(accountId, other, cancellationToken) is null)
        {
            offers.Add(new Avoidance(new AvoidanceId(Guid.CreateVersion7()), accountId, other, clock.GetUtcNow()));
        }
    }
}
