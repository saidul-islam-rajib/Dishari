namespace Platform.Evidence.Contracts.Events;

public sealed record RiderBlockChanged(Guid AccountId, bool Blocked);
