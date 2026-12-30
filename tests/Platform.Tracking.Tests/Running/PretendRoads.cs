using Platform.Dangers;
using Platform.Tracking.Application.Meetings;

namespace Platform.Tracking.Tests.Running;

public sealed class PretendRoads : IRoads
{
    private const double MetresASecond = 10;

    public Place? Pickup { get; set; }

    public bool HasRoad { get; set; } = true;

    public AskedRide? Ride { get; set; }

    public int Asked { get; private set; }

    public Task<AskedRoad?> AskAsync(Guid tripId, Guid riderId, Place from, Place? to, CancellationToken cancellationToken)
    {
        Asked++;

        if (Pickup is null)
        {
            return Task.FromResult<AskedRoad?>(null);
        }

        var goal = to ?? Pickup;
        var metres = (int)Math.Round(from.MetresTo(goal));
        return Task.FromResult<AskedRoad?>(HasRoad
            ? new AskedRoad(Pickup, [from, goal], metres, (int)(metres / MetresASecond))
            : new AskedRoad(Pickup, [], null, null));
    }

    public Task<AskedRide?> AskRideAsync(Guid tripId, Guid riderId, CancellationToken cancellationToken) => Task.FromResult(Ride);
}
