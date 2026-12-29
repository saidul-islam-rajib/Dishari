using System.Text.Json.Serialization;

namespace Platform.Live.Domain.Dangers;

public sealed record Place(double Latitude, double Longitude)
{
    private const double MaximumLatitude = 90;
    private const double MaximumLongitude = 180;
    private const int KeptDecimals = 6;

    private const double EarthRadiusMetres = 6_371_008.8;

    internal const double MetresPerDegree = EarthRadiusMetres * Math.PI / 180;

    [JsonIgnore]
    public bool IsReal => Math.Abs(Latitude) <= MaximumLatitude && Math.Abs(Longitude) <= MaximumLongitude;

    public static Place Create(double latitude, double longitude) =>
        new(Math.Round(latitude, KeptDecimals), Math.Round(longitude, KeptDecimals));

    public double MetresTo(Place other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var latitude = double.DegreesToRadians(other.Latitude - Latitude) / 2;
        var longitude = double.DegreesToRadians(other.Longitude - Longitude) / 2;
        var chord = Math.Pow(Math.Sin(latitude), 2)
            + (Math.Cos(double.DegreesToRadians(Latitude))
                * Math.Cos(double.DegreesToRadians(other.Latitude))
                * Math.Pow(Math.Sin(longitude), 2));
        return 2 * EarthRadiusMetres * Math.Asin(Math.Min(1, Math.Sqrt(chord)));
    }
}

public sealed class Area
{
    private const int FewestCorners = 3;

    private readonly Place[] _corners;

    public Area(IReadOnlyList<Place> corners)
    {
        ArgumentNullException.ThrowIfNull(corners);
        _corners = corners.Count >= FewestCorners && corners.All(corner => corner.IsReal)
            ? [.. corners]
            : throw new ArgumentException("An area needs three real corners.", nameof(corners));
    }

    public IReadOnlyList<Place> Corners => _corners;

    public bool Holds(Place place)
    {
        ArgumentNullException.ThrowIfNull(place);
        var inside = false;

        for (var index = 0; index < _corners.Length; index++)
        {
            var from = _corners[index];
            var to = _corners[(index + 1) % _corners.Length];

            if (IsOnLine(place, from, to))
            {
                return true;
            }

            if (from.Latitude > place.Latitude != to.Latitude > place.Latitude
                && place.Longitude < CrossingOf(place.Latitude, from, to))
            {
                inside = !inside;
            }
        }

        return inside;
    }

    private static double CrossingOf(double latitude, Place from, Place to) =>
        from.Longitude
        + ((latitude - from.Latitude) / (to.Latitude - from.Latitude) * (to.Longitude - from.Longitude));

    private static bool IsOnLine(Place place, Place from, Place to)
    {
        const double Tolerance = 1e-12;
        var cross = ((place.Latitude - from.Latitude) * (to.Longitude - from.Longitude))
            - ((place.Longitude - from.Longitude) * (to.Latitude - from.Latitude));

        return Math.Abs(cross) <= Tolerance
            && place.Latitude >= Math.Min(from.Latitude, to.Latitude)
            && place.Latitude <= Math.Max(from.Latitude, to.Latitude)
            && place.Longitude >= Math.Min(from.Longitude, to.Longitude)
            && place.Longitude <= Math.Max(from.Longitude, to.Longitude);
    }
}
