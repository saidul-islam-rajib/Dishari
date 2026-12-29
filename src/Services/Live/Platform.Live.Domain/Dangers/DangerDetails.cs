namespace Platform.Live.Domain.Dangers;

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

public enum DangerSource
{
    Team,
    Rider,
    Authority,
    Other,
}

public sealed record DangerSize(int? DepthCm, int? WidthCm, int? LengthCm, bool SharpEdge);

public sealed record DangerDetails
{
    public required string Type { get; init; }

    public required Place Place { get; init; }

    public int? Direction { get; init; }

    public RoadKind Road { get; init; }

    public RoadHeight Height { get; init; }

    public bool NearOtherRoad { get; init; }

    public DangerSize? Size { get; init; }

    public DangerSource Source { get; init; }

    public string? Note { get; init; }

    public bool AffectsBothDirections => Direction is null;

    public bool NeedsRoadMatch => NearOtherRoad || Height != RoadHeight.Ground;
}
