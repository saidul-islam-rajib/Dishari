using Platform.Dangers;
using Platform.Evidence.Domain.Rides;

namespace Platform.Evidence.Domain.Finds;

public sealed class RideLine
{
    private const double SecondMs = 1000;
    private const int HalfCircle = Compass.FullCircle / 2;

    private readonly TrackPoint[] _points;
    private readonly double[] _metres;
    private readonly RideTrack _track;
    private readonly double _directionMetres;

    public RideLine(IReadOnlyList<TrackPoint> points, long longestGapMs, double directionMetres)
    {
        ArgumentNullException.ThrowIfNull(points);
        _points = [.. points.OrderBy(point => point.AtMs)];
        _metres = new double[_points.Length];
        _track = new RideTrack(_points, longestGapMs);
        _directionMetres = directionMetres;

        for (var number = 1; number < _points.Length; number++)
        {
            _metres[number] = _metres[number - 1] + Between(_points[number - 1], _points[number]);
        }
    }

    public double? MetresAt(long atMs)
    {
        if (_track.PointAt(atMs) is null)
        {
            return null;
        }

        var next = Array.FindIndex(_points, point => point.AtMs >= atMs);

        if (_points[next].AtMs == atMs)
        {
            return _metres[next];
        }

        var before = _points[next - 1];
        var share = (double)(atMs - before.AtMs) / (_points[next].AtMs - before.AtMs);
        return _metres[next - 1] + ((_metres[next] - _metres[next - 1]) * share);
    }

    public TrackPoint PointAt(double metres)
    {
        var next = Array.FindIndex(_metres, passed => passed >= metres);

        if (next <= 0)
        {
            var end = next < 0 ? _points.Length - 1 : 0;
            return Move(_points[end], DirectionNear(end), metres - _metres[end], 0);
        }

        var share = (metres - _metres[next - 1]) / (_metres[next] - _metres[next - 1]);
        var (before, after) = (_points[next - 1], _points[next]);
        var place = Place.Create(
            before.Latitude + ((after.Latitude - before.Latitude) * share),
            before.Longitude + ((after.Longitude - before.Longitude) * share));
        var first = DirectionNear(next - 1);
        return new TrackPoint(
            before.AtMs + (long)((after.AtMs - before.AtMs) * share),
            place.Latitude,
            place.Longitude,
            Math.Max(before.AccuracyMetres, after.AccuracyMetres),
            before.Speed ?? after.Speed,
            Turn(first, TurnBetween(first, DirectionNear(next)) * share),
            before.Pretended || after.Pretended);
    }

    public double SideOfRoad(double metres, double ahead) =>
        ahead * Math.Sin(double.DegreesToRadians(
            TurnBetween(PointAt(metres).Direction!.Value, PointAt(metres + ahead).Direction!.Value) / 2));

    public TrackPoint Move(double metres, double side)
    {
        var point = PointAt(metres);
        return Move(point, point.Direction!.Value, 0, side);
    }

    private static TrackPoint Move(TrackPoint point, int direction, double ahead, double side)
    {
        var angle = double.DegreesToRadians(direction);
        var north = (ahead * Math.Cos(angle)) - (side * Math.Sin(angle));
        var east = (ahead * Math.Sin(angle)) + (side * Math.Cos(angle));
        var place = Place.Create(
            point.Latitude + (north / Place.MetresPerDegree),
            point.Longitude + (east / (Place.MetresPerDegree * Math.Cos(double.DegreesToRadians(point.Latitude)))));
        return point with { Latitude = place.Latitude, Longitude = place.Longitude, Direction = direction };
    }

    private static double Between(TrackPoint before, TrackPoint after) =>
        before.Speed is { } first && after.Speed is { } second
            ? (first + second) / 2 * (after.AtMs - before.AtMs) / SecondMs
            : PlaceOf(before).MetresTo(PlaceOf(after));

    private static Place PlaceOf(TrackPoint point) => new(point.Latitude, point.Longitude);

    private static int TurnBetween(int first, int second) =>
        ((second - first + Compass.FullCircle + HalfCircle) % Compass.FullCircle) - HalfCircle;

    private static int Turn(int direction, double by) =>
        ((int)Math.Round(direction + by) + Compass.FullCircle) % Compass.FullCircle;

    private int DirectionNear(int number)
    {
        if (_points[number].Direction is { } known)
        {
            return known % Compass.FullCircle;
        }

        var middle = PlaceOf(_points[number]);
        var first = number;
        var last = number;

        while (first > 0 && PlaceOf(_points[first]).MetresTo(middle) < _directionMetres)
        {
            first--;
        }

        while (last < _points.Length - 1 && PlaceOf(_points[last]).MetresTo(middle) < _directionMetres)
        {
            last++;
        }

        var (from, to) = (_points[first], _points[last]);
        var east = (to.Longitude - from.Longitude) * Math.Cos(double.DegreesToRadians(from.Latitude));
        return Turn(0, double.RadiansToDegrees(Math.Atan2(east, to.Latitude - from.Latitude)));
    }
}
