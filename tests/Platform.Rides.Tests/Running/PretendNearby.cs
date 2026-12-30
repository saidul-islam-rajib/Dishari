using System.Collections.Concurrent;
using Platform.Dangers;
using Platform.Rides.Application.Offers;

namespace Platform.Rides.Tests.Running;

public sealed class PretendNearby : INearbyRiders
{
    private readonly ConcurrentDictionary<Guid, NearbyRider> _riders = new();

    public void Put(Guid account, Place place, bool isStanding = true) => _riders[account] = new NearbyRider(account, place, isStanding);

    public Task<IReadOnlyList<NearbyRider>> FindAsync(Place place, int reachMetres, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<NearbyRider>>([.. _riders.Values.Where(one => one.Place.MetresTo(place) <= reachMetres)]);
}
