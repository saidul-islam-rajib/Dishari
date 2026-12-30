using Platform.Dangers;

namespace Platform.Rides.Domain.Routes;

public enum RoadUser
{
    Bike,
    Car,
}

public sealed record Route(int Metres, int Seconds, IReadOnlyList<Place> Line)
{
    private const int MetresInKilometre = 1000;
    private const int SecondsInMinute = 60;

    public decimal Kilometres() => (decimal)Metres / MetresInKilometre;

    public decimal Minutes() => (decimal)Seconds / SecondsInMinute;

    public double MetresFrom(Place place) => Line.MetresFrom(place);

    public double ShareAt(Place place) => Line.ShareAt(place);
}
