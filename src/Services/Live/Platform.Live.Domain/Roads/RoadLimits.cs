namespace Platform.Live.Domain.Roads;

public sealed record RoadLimits
{
    public required double WidestMetres { get; init; }

    public required double LongestGapSeconds { get; init; }

    public required double FastestKmh { get; init; }

    public required double ShortestMetres { get; init; }

    public required double SameMetres { get; init; }

    public required double SameDegrees { get; init; }

    public required double StepMetres { get; init; }

    public required double TidyMetres { get; init; }

    public required int MostRidesCounted { get; init; }

    public required double LaneMetres { get; init; }

    public required int MostLanes { get; init; }

    public required double WholeLineShare { get; init; }

    public required int MaximumParts { get; init; }

    public required int MaximumFixes { get; init; }
}
