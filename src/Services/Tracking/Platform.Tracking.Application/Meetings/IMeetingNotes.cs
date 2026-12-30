using Platform.Dangers;
using Platform.Tracking.Domain.Meetings;

namespace Platform.Tracking.Application.Meetings;

public sealed record MeetingNote(RoadPlan? Plan, Approach? Approach, Wandering? Wandering, RideWatch? Watch, ToldArrival? Arrival = null);

public interface IMeetingNotes
{
    Task<MeetingNote?> ReadAsync(Guid tripId, CancellationToken cancellationToken);

    Task KeepAsync(Guid tripId, RoadPlan plan, TimeSpan keptFor, CancellationToken cancellationToken);

    Task KeepAsync(Guid tripId, Approach approach, TimeSpan keptFor, CancellationToken cancellationToken);

    Task KeepAsync(Guid tripId, Wandering wandering, TimeSpan keptFor, CancellationToken cancellationToken);

    Task KeepAsync(Guid tripId, RideWatch watch, TimeSpan keptFor, CancellationToken cancellationToken);

    Task KeepAsync(Guid tripId, ToldArrival arrival, TimeSpan keptFor, CancellationToken cancellationToken);

    Task<bool> MayAskAsync(Guid tripId, TimeSpan again, CancellationToken cancellationToken);

    Task ForgetAsync(Guid tripId, CancellationToken cancellationToken);
}

public sealed record AskedRoad(Place Pickup, IReadOnlyList<Place> Line, int? Metres, int? Seconds);

public sealed record AskedRide(IReadOnlyList<Place> Stops, IReadOnlyList<Place> Line, int Metres, int Seconds);

public interface IRoads
{
    Task<AskedRoad?> AskAsync(Guid tripId, Guid riderId, Place from, Place? to, CancellationToken cancellationToken);

    Task<AskedRide?> AskRideAsync(Guid tripId, Guid riderId, CancellationToken cancellationToken);
}
