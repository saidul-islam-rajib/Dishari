namespace Platform.Evidence.Domain.Finds;

public sealed record RoadSpot(double Ahead, double Side, double Width);

public sealed record RoadCamera(
    double Height, double Tilt, double Turn, bool LooksBack, double AcrossLength, double DownLength)
{
    private const double LeastFall = 0.01;

    public static RoadCamera Usual(FindRules rules, int width, int height, double tiltDegrees, bool looksBack)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var length = Math.Max(width, height) / 2d / Math.Tan(double.DegreesToRadians(rules.LongSideDegrees) / 2);
        return new RoadCamera(
            rules.UsualHeightMetres,
            double.DegreesToRadians(tiltDegrees),
            0,
            looksBack,
            length / width,
            length / height);
    }

    public double? ReachOf(SeenBox box, double tilt)
    {
        ArgumentNullException.ThrowIfNull(box);
        var fall = FallOf(box, tilt);
        return fall < LeastFall ? null : (Math.Cos(tilt) - (DownOf(box) * Math.Sin(tilt))) / fall;
    }

    public RoadSpot? Locate(SeenBox box)
    {
        ArgumentNullException.ThrowIfNull(box);

        if (ReachOf(box, Tilt) is not { } reach || reach <= 0)
        {
            return null;
        }

        var ahead = Height * reach;
        var depth = Height / FallOf(box, Tilt);
        var side = (depth * (box.MiddleX - 0.5) / AcrossLength) + (ahead * Turn);
        var way = LooksBack ? -1 : 1;
        return new RoadSpot(ahead * way, side * way, depth * box.Width / AcrossLength);
    }

    private double DownOf(SeenBox box) => (box.MiddleY - 0.5) / DownLength;

    private double FallOf(SeenBox box, double tilt) => Math.Sin(tilt) + (DownOf(box) * Math.Cos(tilt));
}
