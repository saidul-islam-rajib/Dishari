namespace Platform.Tracking.Contracts.Events;

public enum ArrivalGoal
{
    Pickup,
    Destination,
}

public sealed record ArrivalChanged(
    Guid TripId, Guid CustomerId, Guid RiderId, ArrivalGoal Goal, DateTimeOffset ArrivesAt, DateTimeOffset At);
