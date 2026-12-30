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

    public double MetresFrom(Place place)
    {
        ArgumentNullException.ThrowIfNull(place);
        return Line.Count == 1
            ? Line[0].MetresTo(place)
            : Line.Zip(Line.Skip(1), (from, to) => MetresFromPart(place, from, to)).Min();
    }

    public double ShareAt(Place place)
    {
        ArgumentNullException.ThrowIfNull(place);
        var parts = Line.Zip(Line.Skip(1), (from, to) => (From: from, To: to, Length: from.MetresTo(to))).ToList();
        var whole = parts.Sum(part => part.Length);

        if (whole <= 0)
        {
            return 0;
        }

        var (done, best, nearest) = (0d, 0d, double.MaxValue);

        foreach (var (from, to, length) in parts)
        {
            var share = ShareOfPart(place, from, to);
            var apart = PointAt(share, from, to).MetresTo(place);

            if (apart < nearest)
            {
                (nearest, best) = (apart, done + (share * length));
            }

            done += length;
        }

        return best / whole;
    }

    private static double MetresFromPart(Place place, Place from, Place to) =>
        PointAt(ShareOfPart(place, from, to), from, to).MetresTo(place);

    private static double ShareOfPart(Place place, Place from, Place to)
    {
        var narrower = Math.Cos(double.DegreesToRadians(place.Latitude));
        var (alongX, alongY) = ((to.Longitude - from.Longitude) * narrower, to.Latitude - from.Latitude);
        var (toX, toY) = ((place.Longitude - from.Longitude) * narrower, place.Latitude - from.Latitude);
        var length = (alongX * alongX) + (alongY * alongY);
        return length > 0 ? Math.Clamp(((toX * alongX) + (toY * alongY)) / length, 0, 1) : 0;
    }

    private static Place PointAt(double share, Place from, Place to) => new(
        from.Latitude + (share * (to.Latitude - from.Latitude)),
        from.Longitude + (share * (to.Longitude - from.Longitude)));
}
