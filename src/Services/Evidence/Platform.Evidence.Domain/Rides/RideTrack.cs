using Platform.Dangers;

namespace Platform.Evidence.Domain.Rides;

public sealed record TrackPoint(
    long AtMs, double Latitude, double Longitude, double AccuracyMetres, double? Speed, int? Direction, bool Pretended);

public sealed class RideTrack(IReadOnlyList<TrackPoint> points, long longestGapMs)
{
    private readonly TrackPoint[] _points = [.. points.OrderBy(point => point.AtMs)];

    public TrackPoint? PointAt(long atMs)
    {
        var next = Array.FindIndex(_points, point => point.AtMs >= atMs);

        if (next < 0)
        {
            return null;
        }

        var after = _points[next];

        if (after.AtMs == atMs)
        {
            return after;
        }

        if (next == 0)
        {
            return null;
        }

        var before = _points[next - 1];
        var gap = after.AtMs - before.AtMs;
        return gap > longestGapMs ? null : Between(before, after, (double)(atMs - before.AtMs) / gap, atMs);
    }

    private static TrackPoint Between(TrackPoint before, TrackPoint after, double share, long atMs)
    {
        var place = Place.Create(
            before.Latitude + ((after.Latitude - before.Latitude) * share),
            before.Longitude + ((after.Longitude - before.Longitude) * share));
        return new TrackPoint(
            atMs,
            place.Latitude,
            place.Longitude,
            Math.Max(before.AccuracyMetres, after.AccuracyMetres),
            before.Speed + ((after.Speed - before.Speed) * share) ?? before.Speed ?? after.Speed,
            (share < 0.5 ? before.Direction ?? after.Direction : after.Direction ?? before.Direction),
            before.Pretended || after.Pretended);
    }
}
