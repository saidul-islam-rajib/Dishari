using Platform.Dangers;
using Platform.Domain;

namespace Platform.Tracking.Domain.Paths;

public readonly record struct PathPartId(Guid Value) : IEntityId<PathPartId>
{
    public static PathPartId From(Guid value) => new(value);
}

public sealed record PathPoint(Place Place, double AccuracyMetres, DateTimeOffset At);

public sealed class PathPart : AggregateRoot<PathPartId>
{
    public PathPart(PathPartId id, Guid tripId, Guid customerId, Guid riderId, IReadOnlyList<PathPoint> points, DateTimeOffset savedAt)
        : base(id) => (TripId, CustomerId, RiderId, Points, SavedAt) = (tripId, customerId, riderId, points, savedAt);

    private PathPart()
    {
    }

    public Guid TripId { get; private set; }

    public Guid CustomerId { get; private set; }

    public Guid RiderId { get; private set; }

    public IReadOnlyList<PathPoint> Points { get; private set; } = [];

    public DateTimeOffset SavedAt { get; private set; }

    public static IReadOnlyList<PathPoint> Join(IEnumerable<PathPoint> points) =>
        [.. points.DistinctBy(point => point.At).OrderBy(point => point.At)];
}
