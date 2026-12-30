using System.Text.Json;
using Platform.Dangers;
using Platform.Evidence.Domain.Finds;
using Platform.Evidence.Domain.Rides;

namespace Platform.Evidence.Tests.Finds;

internal sealed record DrawnHole(double Along, double Side, double Width = 0.6, string Type = "pothole");

internal sealed record DrawnRide
{
    public const long LongestGapMs = 4000;

    private const int Every = 250;
    private const double HoleLength = 0.5;
    private const double SmallestSide = 0.002;
    private const double Tick = 0.01;
    private const double BrakeSeconds = 2;
    private const double Latitude = 23.72;
    private const double Longitude = 90.4;

    public static FindRules Rules { get; } = JsonSerializer.Deserialize<FindRules>(
        File.ReadAllText(Path.Combine(RepositoryRoot(), "config", "finds.json")), JsonSerializerOptions.Web)!;

    public double Speed { get; init; } = 11;

    public double Seconds { get; init; } = 20;

    public double Height { get; init; } = 1.1;

    public double Tilt { get; init; } = 10;

    public double Turned { get; init; }

    public bool LooksBack { get; init; }

    public int FilmWidth { get; init; } = 1920;

    public int FilmHeight { get; init; } = 1080;

    public double LongSideDegrees { get; init; } = 66;

    public double SeesMetres { get; init; } = 15;

    public double BendRadius { get; init; } = double.PositiveInfinity;

    public Func<double, double> Slope { get; init; } = _ => 0;

    public (double From, double To) Stands { get; init; }

    public double GpsMetres { get; init; }

    public double BoxFault { get; init; }

    public bool KnowsSpeed { get; init; } = true;

    public int Seed { get; init; } = 1;

    public static Place PlaceOf(double north, double east) => new(
        Latitude + (north / Place.MetresPerDegree),
        Longitude + (east / (Place.MetresPerDegree * Math.Cos(double.DegreesToRadians(Latitude)))));

    public double PassedAt(double second) =>
        Enumerable.Range(0, (int)(second / Tick)).Sum(tick => SpeedAt((tick + 0.5) * Tick) * Tick);

    public Place TruePlace(DrawnHole hole)
    {
        var (north, east, angle) = RoadAt(hole.Along);
        return PlaceOf(north - (hole.Side * Math.Sin(angle)), east + (hole.Side * Math.Cos(angle)));
    }

    public Place PlaceAt(double second)
    {
        var (north, east, _) = RoadAt(PassedAt(second));
        return PlaceOf(north, east);
    }

    public IReadOnlyList<TrackPoint> Points()
    {
        var chance = new Random(Seed);
        return [.. Enumerable.Range(0, (int)Seconds + 1).Select(second =>
        {
            var (north, east, angle) = RoadAt(PassedAt(second));
            var place = PlaceOf(north + (Shake(chance) * GpsMetres), east + (Shake(chance) * GpsMetres));
            return new TrackPoint(
                second * 1000, place.Latitude, place.Longitude, Math.Max(3, GpsMetres),
                KnowsSpeed ? SpeedAt(second) : null,
                KnowsSpeed ? ((int)Math.Round(double.RadiansToDegrees(angle)) + 360) % 360 : null,
                false);
        })];
    }

    public SeenFilm Film(params DrawnHole[] holes) => Film(holes, (_, finds) => finds);

    public SeenFilm Film(IReadOnlyList<DrawnHole> holes, Func<long, IReadOnlyList<SeenFind>, IReadOnlyList<SeenFind>> change)
    {
        var chance = new Random(Seed);
        return new SeenFilm(FilmWidth, FilmHeight, [.. Enumerable.Range(0, (int)(Seconds * 1000) / Every)
            .Select(number => (long)number * Every)
            .Select(atMs => new SeenLook(atMs, change(atMs, [.. holes.Select(hole => See(hole, atMs, chance)).OfType<SeenFind>()])))]);
    }

    public IReadOnlyList<FilmHole> Find(SeenFilm film) => new FilmHoles(Rules, LongestGapMs).Find(film, Points());

    public IReadOnlyList<FilmHole> Find(params DrawnHole[] holes) => Find(Film(holes));

    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);

        while (!File.Exists(Path.Combine(folder!.FullName, "config", "finds.json")))
        {
            folder = folder.Parent;
        }

        return folder.FullName;
    }

    private double SpeedAt(double second) => Stands.To > Stands.From
        ? Speed * Math.Clamp(Math.Max(Stands.From - second, second - Stands.To) / BrakeSeconds, 0, 1)
        : Speed;

    private static double Shake(Random chance) =>
        Math.Sqrt(-2 * Math.Log(1 - chance.NextDouble())) * Math.Cos(2 * Math.PI * chance.NextDouble());

    private (double North, double East, double Angle) RoadAt(double metres)
    {
        if (double.IsInfinity(BendRadius))
        {
            return (metres, 0, 0);
        }

        var angle = metres / BendRadius;
        return (BendRadius * Math.Sin(angle), BendRadius * (1 - Math.Cos(angle)), angle);
    }

    private SeenFind? See(DrawnHole hole, long atMs, Random chance)
    {
        var passed = PassedAt(atMs / 1000d);
        var (north, east, angle) = RoadAt(passed);
        var (holeNorth, holeEast, holeAngle) = RoadAt(hole.Along);
        north = holeNorth - (hole.Side * Math.Sin(holeAngle)) - north;
        east = holeEast + (hole.Side * Math.Cos(holeAngle)) - east;
        angle += double.DegreesToRadians(Turned) + (LooksBack ? Math.PI : 0);
        var ahead = (north * Math.Cos(angle)) + (east * Math.Sin(angle));
        var side = (east * Math.Cos(angle)) - (north * Math.Sin(angle));

        if (ahead <= 0.5 || ahead > SeesMetres)
        {
            return null;
        }

        var tilt = double.DegreesToRadians(Tilt + Slope(passed));
        var length = Math.Max(FilmWidth, FilmHeight) / 2d / Math.Tan(double.DegreesToRadians(LongSideDegrees) / 2);
        double Down(double at) => 0.5 + (length / FilmHeight
            * ((Height * Math.Cos(tilt)) - (at * Math.Sin(tilt))) / ((at * Math.Cos(tilt)) + (Height * Math.Sin(tilt))));
        double Across(double at) => 0.5 + (length / FilmWidth * at / ((ahead * Math.Cos(tilt)) + (Height * Math.Sin(tilt))));
        var fault = () => Shake(chance) * BoxFault;
        var left = Math.Clamp(Across(side - (hole.Width / 2)) + fault(), 0, 1);
        var right = Math.Clamp(Across(side + (hole.Width / 2)) + fault(), 0, 1);
        var top = Math.Clamp(Down(ahead + (HoleLength / 2)) + fault(), 0, 1);
        var bottom = Math.Clamp(Down(Math.Max(0.1, ahead - (HoleLength / 2))) + fault(), 0, 1);
        bottom = Math.Max(bottom, top + SmallestSide);
        return right - left < SmallestSide || top >= 1
            ? null
            : new SeenFind(hole.Type, 0.9, new SeenBox(left, top, right - left, bottom - top));
    }
}
