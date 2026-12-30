using Platform.Dangers;
using Platform.Domain;
using Platform.Rides.Domain.Prices;
using Platform.Rides.Domain.Routes;

namespace Platform.Rides.Domain.Trips;

public readonly record struct TripId(Guid Value) : IEntityId<TripId>
{
    public static TripId From(Guid value) => new(value);
}

public enum TripState
{
    Searching,
    Accepted,
    Arrived,
    Riding,
    Finished,
    Closed,
    Cancelled,
    NotFound,
}

public enum SearchHint
{
    ChosenRiderGone,
    NoWomanNearby,
}

public enum PayWay
{
    Cash,
    Online,
}

public enum PickupWay
{
    Message,
    Call,
    Wait,
}

public enum TripPerson
{
    Customer,
    Rider,
    Team,
    Platform,
}

public sealed record TripStop(Place Place, string? Name);

public sealed record TripPlan(
    IReadOnlyList<TripStop> Stops, string Kind, PriceLevel Level, Guid AreaId, Route Route, RoadUser User, Price Price, long FeePaisa, int WaitMinutes)
{
    public Place Pickup() => Stops[0].Place;

    public Place Goal() => Stops[^1].Place;
}

public sealed record TripWishes(
    bool IsQuiet = false,
    PickupWay Pickup = PickupWay.Message,
    string? FindMe = null,
    bool WantsWoman = false,
    bool KeepsLooking = false,
    Guid? RiderId = null,
    bool Rematches = false);

public sealed record Traveller(byte[] NameContent, byte[] NumberContent);

public sealed record TripStep(DateTimeOffset At, TripPerson By, string What);
