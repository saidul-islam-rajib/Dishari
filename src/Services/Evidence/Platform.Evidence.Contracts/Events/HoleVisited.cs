namespace Platform.Evidence.Contracts.Events;

public sealed record HoleVisited(
    Guid VisitId,
    Guid HoleId,
    bool Repaired,
    double Latitude,
    double Longitude,
    double AccuracyMetres,
    DateTimeOffset SeenAt,
    Guid VisitedBy);
