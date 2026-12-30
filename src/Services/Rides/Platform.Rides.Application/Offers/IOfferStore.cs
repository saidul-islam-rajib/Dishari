using Platform.Dangers;
using Platform.Rides.Domain.Offers;
using Platform.Rides.Domain.Trips;
using Platform.Rides.Domain.Work;

namespace Platform.Rides.Application.Offers;

public sealed record NearbyRider(Guid AccountId, Place Place, bool IsStanding);

public interface INearbyRiders
{
    Task<IReadOnlyList<NearbyRider>> FindAsync(Place place, int reachMetres, CancellationToken cancellationToken);
}

public interface IOfferStore
{
    Task<IReadOnlyList<TripId>> ListDueAsync(DateTimeOffset now, CancellationToken cancellationToken);

    Task<Offer?> FindAsync(OfferId id, CancellationToken cancellationToken);

    Task<TripId?> FindTripAsync(OfferId id, Guid riderId, CancellationToken cancellationToken);

    Task<Offer?> FindWaitingAsync(TripId tripId, CancellationToken cancellationToken);

    Task<Offer?> FindForRiderAsync(Guid riderId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Offer>> ListAsync(TripId tripId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Rider>> ListFreeAsync(IReadOnlyCollection<Guid> accounts, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> ListAvoidedAsync(Guid accountId, CancellationToken cancellationToken);

    Task<Avoidance?> FindAvoidanceAsync(Guid accountId, Guid otherId, CancellationToken cancellationToken);

    void Add(Offer offer);

    void Add(Avoidance avoidance);

    void Remove(Avoidance avoidance);

    Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken);
}
