namespace Platform.Dangers;

public static class WayLine
{
    public static double MetresFrom(this IReadOnlyList<Place> line, Place place)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(place);
        return line.Count == 1
            ? line[0].MetresTo(place)
            : line.Zip(line.Skip(1), (from, to) => PointAt(ShareOfPart(place, from, to), from, to).MetresTo(place)).Min();
    }

    public static double ShareAt(this IReadOnlyList<Place> line, Place place)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(place);
        var parts = line.Zip(line.Skip(1), (from, to) => (From: from, To: to, Length: from.MetresTo(to))).ToList();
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
