using Platform.Dangers;
using Platform.Live.Domain.Dangers;

namespace Platform.Live.Domain.Roads;

internal readonly record struct Flat(double East, double North)
{
    public double Length => Math.Sqrt((East * East) + (North * North));

    public static Flat operator +(Flat one, Flat other) => new(one.East + other.East, one.North + other.North);

    public static Flat operator -(Flat one, Flat other) => new(one.East - other.East, one.North - other.North);

    public static Flat operator *(Flat one, double share) => new(one.East * share, one.North * share);

    public double Dot(Flat other) => (East * other.East) + (North * other.North);

    public double DegreesTo(Flat other)
    {
        var lengths = Length * other.Length;
        return lengths == 0 ? 0 : double.RadiansToDegrees(Math.Acos(Math.Clamp(Dot(other) / lengths, -1, 1)));
    }
}

internal sealed class Plane(Place middle)
{
    private readonly double _east = Place.MetresPerDegree * Math.Cos(double.DegreesToRadians(middle.Latitude));

    public Flat ToFlat(Place place) =>
        new((place.Longitude - middle.Longitude) * _east, (place.Latitude - middle.Latitude) * Place.MetresPerDegree);

    public Place ToPlace(Flat flat) =>
        Place.Create(middle.Latitude + (flat.North / Place.MetresPerDegree), middle.Longitude + (flat.East / _east));
}
