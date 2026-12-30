namespace Platform.Identity.Contracts.Events;

public sealed record RiderProfileChanged(
    Guid AccountId, bool MayRide, string? Vehicle, int Seats, DateOnly? GoodUntil, bool? IsWoman, int Version);
