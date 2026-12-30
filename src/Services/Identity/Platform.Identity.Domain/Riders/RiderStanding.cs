namespace Platform.Identity.Domain.Riders;

public sealed record RiderStanding(bool MayRide, string? Vehicle, int Seats, DateOnly? GoodUntil, bool? IsWoman)
{
    public static RiderStanding None { get; } = new(false, null, 0, null, null);
}
