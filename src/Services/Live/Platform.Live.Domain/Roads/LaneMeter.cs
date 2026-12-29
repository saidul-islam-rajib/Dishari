using Platform.Live.Domain.Dangers;

namespace Platform.Live.Domain.Roads;

public sealed record LaneTrust(double SureShare, double LineErrorMetres);

public sealed record LaneScore(int SureRight, int SureWrong, int UnsureRight, int UnsureWrong)
{
    public static LaneScore Nothing { get; } = new(0, 0, 0, 0);

    public LaneScore With(bool isSure, bool isRight) => (isSure, isRight) switch
    {
        (true, true) => this with { SureRight = SureRight + 1 },
        (true, false) => this with { SureWrong = SureWrong + 1 },
        (false, true) => this with { UnsureRight = UnsureRight + 1 },
        _ => this with { UnsureWrong = UnsureWrong + 1 },
    };
}

public sealed class LaneMeter(RoadLimits limits, LaneTrust trust)
{
    private const double LeastOnRoad = 0.5;

    public LaneScore Measure(IReadOnlyList<RidePart> parts, IReadOnlyList<RoadLine> known)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(known);
        var score = LaneScore.Nothing;

        foreach (var part in parts)
        {
            if (part.Kept is not { } kept)
            {
                continue;
            }

            RideFix[] fixes = [.. part.Fixes.Where(IsGood).OrderBy(fix => fix.Seconds)];

            if (fixes.Length < 2)
            {
                continue;
            }

            var plane = new Plane(fixes[0].Place);
            var ridden = new Track([.. fixes.Select(fix => plane.ToFlat(fix.Place))]);
            (RoadLanes Lanes, Track Track)[] lines =
            [
                .. known
                    .Where(line => line.Road == part.Road && line.Height == part.Height && line.Lanes?.Count == kept.Lanes)
                    .Select(line => (line.Lanes!, new Track([.. line.Points.Select(plane.ToFlat)]))),
            ];

            for (var index = 0; index < fixes.Length; index++)
            {
                if (FindShares(ridden, index, fixes[index].AccuracyMetres, lines) is { } shares)
                {
                    var likeliest = Array.IndexOf(shares, shares.Max());
                    score = score.With(shares[likeliest] > trust.SureShare, likeliest == kept.Lane - 1);
                }
            }
        }

        return score;
    }

    private bool IsGood(RideFix fix) =>
        !fix.Pretended
        && fix.Place.IsReal
        && double.IsFinite(fix.Seconds)
        && fix.AccuracyMetres >= 0
        && fix.AccuracyMetres <= limits.WidestMetres;

    private double[]? FindShares(Track ridden, int index, double accuracy, (RoadLanes Lanes, Track Track)[] lines)
    {
        var way = ridden.WayAt(index);

        if (way.Length == 0)
        {
            return null;
        }

        var found = lines
            .Select(line => (line.Lanes, Spot: line.Track.FindNearest(
                ridden.Points[index], way, limits.SameMetres, limits.SameDegrees)))
            .Where(line => line.Spot is not null)
            .OrderBy(line => line.Spot!.Value.Metres)
            .FirstOrDefault();

        if (found.Spot is not { } spot)
        {
            return null;
        }

        var right = (ridden.Points[index] - spot.Point).Dot(new Flat(way.North, -way.East)) / way.Length;
        var error = double.Hypot(accuracy, trust.LineErrorMetres / Math.Sqrt(Math.Max(found.Lanes.Rides, 1)));
        return SharesOf(found.Lanes, right, error);
    }

    private static double[]? SharesOf(RoadLanes lanes, double right, double error)
    {
        var start = -lanes.Count * lanes.Metres / 2;
        double[] masses =
        [
            .. Enumerable.Range(0, lanes.Count).Select(lane =>
                ShareBelow((start + ((lane + 1) * lanes.Metres) - right) / error)
                - ShareBelow((start + (lane * lanes.Metres) - right) / error)),
        ];
        var onRoad = masses.Sum();
        return onRoad < LeastOnRoad ? null : [.. masses.Select(mass => mass / onRoad)];
    }

    private static double ShareBelow(double value)
    {
        const double StepSize = 0.2316419;
        ReadOnlySpan<double> parts = [0.319381530, -0.356563782, 1.781477937, -1.821255978, 1.330274429];
        var step = 1 / (1 + (StepSize * Math.Abs(value)));
        var sum = 0.0;

        for (var index = parts.Length - 1; index >= 0; index--)
        {
            sum = (sum + parts[index]) * step;
        }

        var tail = Math.Exp(-value * value / 2) / Math.Sqrt(Math.Tau) * sum;
        return value >= 0 ? 1 - tail : tail;
    }
}
