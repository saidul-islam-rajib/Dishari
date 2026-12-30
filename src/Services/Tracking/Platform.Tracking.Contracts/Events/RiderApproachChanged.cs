namespace Platform.Tracking.Contracts.Events;

public enum RiderApproach
{
    Coming,
    Standing,
    WrongWay,
    AtPickup,
}

public sealed record RiderApproachChanged(Guid TripId, Guid RiderId, RiderApproach State, DateTimeOffset At);
