namespace Platform.Rides.Contracts.Roads;

public sealed record RoadPoint(double Latitude, double Longitude);

public sealed record AskTripRoad(Guid TripId, Guid RiderId, RoadPoint From, RoadPoint? To);

public sealed record FoundRoad(int Metres, int Seconds, IReadOnlyList<RoadPoint> Line);

public sealed record TripRoad(RoadPoint Pickup, FoundRoad? Road);

public static class RoadPaths
{
    public const string ToCustomer = "trip-road";
}
