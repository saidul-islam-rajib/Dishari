using System.Text.Json.Serialization;

namespace Platform.Dangers;

public enum RoadKind
{
    Main,
    ServiceLane,
    Alley,
}

public enum RoadHeight
{
    Ground,
    Raised,
    Below,
}

public enum RoadLane
{
    Left,
    Middle,
    Right,
}

public enum DangerSource
{
    Team,
    Rider,
    Authority,
    Other,
}

public enum DangerLevel
{
    Ignorable,
    Serious,
}

public sealed record DangerSize(int? DepthCm, int? WidthCm, int? LengthCm, bool SharpEdge)
{
    [JsonIgnore]
    public bool TellsLevel => SharpEdge || DepthCm is not null;

    public DangerLevel LevelFor(int seriousDepthCm) =>
        SharpEdge || DepthCm is null || DepthCm >= seriousDepthCm ? DangerLevel.Serious : DangerLevel.Ignorable;

    public DangerSize With(DangerSize other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return new DangerSize(
            Larger(DepthCm, other.DepthCm),
            Larger(WidthCm, other.WidthCm),
            Larger(LengthCm, other.LengthCm),
            SharpEdge || other.SharpEdge);
    }

    private static int? Larger(int? first, int? second) =>
        first is null || second is null ? first ?? second : Math.Max(first.Value, second.Value);
}

public sealed record DangerDetails
{
    public required string Type { get; init; }

    public required Place Place { get; init; }

    public int? Direction { get; init; }

    public RoadLane? Lane { get; init; }

    public RoadKind Road { get; init; }

    public RoadHeight Height { get; init; }

    public bool NearOtherRoad { get; init; }

    public DangerSize? Size { get; init; }

    public DangerLevel? ChosenLevel { get; init; }

    public DangerSource Source { get; init; }

    public string? Note { get; init; }

    [JsonIgnore]
    public bool AffectsBothDirections => Direction is null;

    [JsonIgnore]
    public bool NeedsRoadMatch => NearOtherRoad || Height != RoadHeight.Ground;

    public bool CoversDirectionOf(DangerDetails other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Direction is not { } own
            || (other.Direction is { } theirs && Compass.Difference(own, theirs) <= Compass.QuarterCircle);
    }

    public DangerDetails With(DangerDetails other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return this with
        {
            Lane = Lane == other.Lane ? Lane : null,
            Size = Size is null || other.Size is null ? Size : Size.With(other.Size),
            NearOtherRoad = NearOtherRoad || other.NearOtherRoad,
            ChosenLevel = ChosenLevel == DangerLevel.Serious || other.ChosenLevel == DangerLevel.Serious
                ? DangerLevel.Serious
                : ChosenLevel is null || other.ChosenLevel is null ? null : DangerLevel.Ignorable,
        };
    }

    public DangerLevel LevelFor(int seriousDepthCm) =>
        ChosenLevel ?? Size?.LevelFor(seriousDepthCm) ?? DangerLevel.Serious;
}
