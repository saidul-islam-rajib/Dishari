namespace Platform.Rides.Contracts.Events;

public sealed record TripRiderLeft(Guid TripId, Guid CustomerId, Guid RiderId, DateTimeOffset At);

public sealed record TripStarted(Guid TripId, Guid CustomerId, Guid RiderId, DateTimeOffset At);

public sealed record TripFilmed(Guid TripId, Guid CustomerId, Guid RiderId, DateTimeOffset At);

public sealed record TripFinished(Guid TripId, Guid CustomerId, Guid RiderId, int Metres, bool IsEarly, DateTimeOffset At);

public sealed record TripRouteChanged(Guid TripId, Guid CustomerId, Guid? RiderId, DateTimeOffset At);

public sealed record TripCancelled(Guid TripId, Guid CustomerId, Guid RiderId, DateTimeOffset At);
