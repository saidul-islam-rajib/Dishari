namespace Platform.Tracking.Contracts.Events;

public enum TripDoubt
{
    LongStop,
    OtherRoad,
}

public sealed record TripLooksUnusual(
    Guid Number, Guid TripId, Guid CustomerId, Guid RiderId, TripDoubt Doubt, double Latitude, double Longitude, double AccuracyMetres, DateTimeOffset At);
