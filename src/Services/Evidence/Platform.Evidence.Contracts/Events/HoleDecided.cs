namespace Platform.Evidence.Contracts.Events;

public sealed record HoleDecided(
    Guid HoleId, int Number, bool Approved, HoleDetails Details, DateTimeOffset SeenAt, Guid? DecidedBy, DateTimeOffset DecidedAt, string? Reason);

public sealed record HoleDetails
{
    public required string Type { get; init; }

    public required double Latitude { get; init; }

    public required double Longitude { get; init; }

    public int? Direction { get; init; }

    public string? Lane { get; init; }

    public required string Road { get; init; }

    public required string Height { get; init; }

    public bool NearOtherRoad { get; init; }

    public HoleSize? Size { get; init; }

    public string? ChosenLevel { get; init; }

    public required string Source { get; init; }

    public string? Note { get; init; }
}

public sealed record HoleSize(int? DepthCm, int? WidthCm, int? LengthCm, bool SharpEdge);
