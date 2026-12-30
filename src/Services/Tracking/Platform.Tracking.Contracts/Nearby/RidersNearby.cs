namespace Platform.Tracking.Contracts.Nearby;

public sealed record AskRidersNearby(double Latitude, double Longitude, int ReachMetres);

public sealed record RiderNearby(Guid AccountId, double Latitude, double Longitude, bool IsStanding);

public static class NearbyPaths
{
    public const string Riders = "riders-nearby";
}
