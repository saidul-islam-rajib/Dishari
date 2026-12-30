namespace Platform.Rides.Contracts.Events;

public sealed record TripAccepted(Guid TripId, Guid CustomerId, Guid RiderId, DateTimeOffset At);
