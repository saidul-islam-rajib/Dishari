using System.Text.Json.Serialization;

namespace Platform.Dangers;

public sealed record Place(double Latitude, double Longitude)
{
    private const double MaximumLatitude = 90;
    private const double MaximumLongitude = 180;
    private const int KeptDecimals = 6;

    private const double EarthRadiusMetres = 6_371_008.8;

    public const double MetresPerDegree = EarthRadiusMetres * Math.PI / 180;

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
