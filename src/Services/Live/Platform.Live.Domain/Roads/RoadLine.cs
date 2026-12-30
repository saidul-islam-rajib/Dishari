using Platform.Dangers;
using Platform.Domain;
using Platform.Live.Domain.Dangers;

namespace Platform.Live.Domain.Roads;

public readonly record struct RoadLineId(Guid Value) : IEntityId<RoadLineId>
{
    public static RoadLineId From(Guid value) => new(value);
}

public sealed class RoadLine : AggregateRoot<RoadLineId>
{
    private RoadLine(RoadLineId id)
        : base(id)
    {
    }

    private RoadLine()
    {
    }

    public RoadKind Road { get; private set; }

    public RoadHeight Height { get; private set; }

    public IReadOnlyList<Place> Points { get; private set; } = [];

    public RoadLanes? Lanes { get; private set; }

    public string? Name { get; private set; }

    public int Rides { get; private set; }

    public DateTimeOffset LearnedAt { get; private set; }

    public int Version { get; private set; }

    public static RoadLine Create(
        RoadLineId id,
        RoadKind road,
        RoadHeight height,
        IReadOnlyList<Place> points,
        DateTimeOffset at,
        RoadLanes? lanes = null)
    {
        var line = new RoadLine(id) { Road = road, Height = height };
        line.Learn(points, at, lanes);
        return line;
    }

    public void Learn(IReadOnlyList<Place> points, DateTimeOffset at, RoadLanes? lanes = null)
    {
        ArgumentNullException.ThrowIfNull(points);
        Points = points.Count > 1 ? points : throw new ArgumentException("A road line needs two points.", nameof(points));
        Lanes = lanes;
        Rides++;
        LearnedAt = at;
        Version++;
    }

    public void Rename(string? name)
    {
        Name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        Version++;
    }

    public IReadOnlyList<string> CellsOf(double cellDegrees)
    {
        const int StepsInCell = 4;
        var cells = new HashSet<string>(StringComparer.Ordinal);

        foreach (var (from, to) in Points.Zip(Points.Skip(1)))
        {
            var north = to.Latitude - from.Latitude;
            var east = to.Longitude - from.Longitude;
            var steps = (int)Math.Ceiling(Math.Max(Math.Abs(north), Math.Abs(east)) / cellDegrees * StepsInCell) + 1;

            for (var step = 0; step <= steps; step++)
            {
                var share = (double)step / steps;
                cells.Add(MapCell.KeyOf(
                    new Place(from.Latitude + (north * share), from.Longitude + (east * share)), cellDegrees));
            }
        }

        return [.. cells];
    }
}

public readonly record struct RoadRideId(Guid Value) : IEntityId<RoadRideId>
{
    public static RoadRideId From(Guid value) => new(value);
}

public sealed class RoadRide : AggregateRoot<RoadRideId>
{
    public RoadRide(RoadRideId id, Guid addedBy, DateTimeOffset addedAt, LearnedRoads learned, LaneScore lane)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(learned);
        AddedBy = addedBy;
        AddedAt = addedAt;
        NewLines = learned.New.Count;
        BetterLines = learned.Better.Count;
        Lane = lane;
    }

    private RoadRide()
    {
    }

    public Guid AddedBy { get; private set; }

    public DateTimeOffset AddedAt { get; private set; }

    public int NewLines { get; private set; }

    public int BetterLines { get; private set; }

    public LaneScore Lane { get; private set; } = LaneScore.Nothing;
}
