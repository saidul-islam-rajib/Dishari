using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Platform.Dangers;

namespace Platform.Evidence.Domain.Training;

public enum RoadSide
{
    Learning,
    Tuning,
    Hidden,
    Border,
}

public sealed record SideShares(int HiddenPercent, int TuningPercent);

public sealed class RoadSquare(string key, RoadSide side)
{
    private const uint Whole = 100;

    public string Key { get; private set; } = key;

    public RoadSide Side { get; private set; } = side;

    public static RoadSquare Choose(string key, SideShares shares)
    {
        ArgumentNullException.ThrowIfNull(shares);
        var number = BinaryPrimitives.ReadUInt32BigEndian(SHA256.HashData(Encoding.UTF8.GetBytes(key))) % Whole;
        var side = number < shares.HiddenPercent ? RoadSide.Hidden
            : number < shares.HiddenPercent + shares.TuningPercent ? RoadSide.Tuning
            : RoadSide.Learning;
        return new RoadSquare(key, side);
    }

    public static RoadSide SideOf(IReadOnlyCollection<RoadSquare> near)
    {
        ArgumentNullException.ThrowIfNull(near);
        var sides = near.Select(square => square.Side).Distinct().ToArray();
        return sides.Length == 1 ? sides[0] : RoadSide.Border;
    }
}

public sealed record RoadGrid(int SquareMetres, int BorderMetres)
{
    private const double DegreesToRadians = Math.PI / 180;

    public IReadOnlyList<string> SquaresNear(Place place)
    {
        ArgumentNullException.ThrowIfNull(place);
        var north = place.Latitude * Place.MetresPerDegree;
        return [.. StepsNear(north).SelectMany(row => ColumnsNear(place.Longitude, row)
            .Select(column => string.Create(CultureInfo.InvariantCulture, $"{row}:{column}")))];
    }

    private IEnumerable<long> ColumnsNear(double longitude, long row)
    {
        var middle = (row + 0.5) * SquareMetres / Place.MetresPerDegree;
        return StepsNear(longitude * Place.MetresPerDegree * Math.Cos(middle * DegreesToRadians));
    }

    private IEnumerable<long> StepsNear(double metres)
    {
        var first = (long)Math.Floor((metres - BorderMetres) / SquareMetres);
        var last = (long)Math.Floor((metres + BorderMetres) / SquareMetres);

        for (var step = first; step <= last; step++)
        {
            yield return step;
        }
    }
}
