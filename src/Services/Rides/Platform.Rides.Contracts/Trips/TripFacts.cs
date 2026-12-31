namespace Platform.Rides.Contracts.Trips;

public static class TripFactPaths
{
    public const string Caller = "Support";
    public const string OfTrip = "trip-facts";
}

public sealed record AskTripFacts(Guid TripId, Guid AccountId);

public sealed record FactPlace(double Latitude, double Longitude, string? Name);

public sealed record FactPrice(string Kind, long Paisa);

public sealed record TripFacts(
    Guid TripId,
    bool IsRider,
    Guid? OtherId,
    string State,
    string Kind,
    DateTimeOffset BookedAt,
    DateTimeOffset? AcceptedAt,
    DateTimeOffset? ArrivedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? EndedAt,
    IReadOnlyList<FactPlace> Booked,
    FactPlace? Left,
    int? LeftMetresAway,
    string? EndReason,
    int BookedMetres,
    int? DrivenMetres,
    IReadOnlyList<FactPrice> Price,
    long TotalPaisa,
    long ToPayPaisa,
    string PayWay,
    bool CustomerSaysPaid,
    bool RiderSaysPaid);
