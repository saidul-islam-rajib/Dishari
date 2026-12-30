namespace Platform.Support.Contracts.Events;

public sealed record TripShareWanted(Guid ShareId, Guid TripId, Guid AccountId, string CodeHash, DateTimeOffset At);
