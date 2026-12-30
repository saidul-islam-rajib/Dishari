using Platform.Dangers;
using Platform.Domain;

namespace Platform.Rides.Domain.Areas;

public readonly record struct RideAreaId(Guid Value) : IEntityId<RideAreaId>
{
    public static RideAreaId From(Guid value) => new(value);
}

public sealed record AreaPause(string Note, DateTimeOffset? Until);

public sealed record AreaDetails
{
    public required string Name { get; init; }

    public required IReadOnlyList<Place> Corners { get; init; }

    public IReadOnlyList<string> Kinds { get; init; } = [];

    public IReadOnlyList<OpeningHours> Hours { get; init; } = [];
}

public sealed class RideArea : AggregateRoot<RideAreaId>
{
    public RideArea(RideAreaId id, AreaDetails details)
        : base(id) => Take(details);

    private RideArea()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public IReadOnlyList<Place> Corners { get; private set; } = [];

    public IReadOnlyList<string> Kinds { get; private set; } = [];

    public IReadOnlyList<OpeningHours> Hours { get; private set; } = [];

    public AreaPause? Pause { get; private set; }

    public int Version { get; private set; } = 1;

    public void Change(AreaDetails details)
    {
        Take(details);
        Version++;
    }

    public void Stop(AreaPause pause)
    {
        ArgumentNullException.ThrowIfNull(pause);
        Pause = pause;
        Version++;
    }

    public void GoOn()
    {
        Pause = null;
        Version++;
    }

    public bool Holds(Place place) => new Area(Corners).Holds(place);

    public double SquareMetres()
    {
        var middle = Math.Cos(double.DegreesToRadians(Corners.Average(corner => corner.Latitude)));
        var twice = Corners.Select((from, index) =>
        {
            var to = Corners[(index + 1) % Corners.Count];
            return (from.Longitude * to.Latitude) - (to.Longitude * from.Latitude);
        }).Sum();
        return Math.Abs(twice) / 2 * middle * Place.MetresPerDegree * Place.MetresPerDegree;
    }

    public AreaPause? PauseAt(DateTimeOffset now) => Pause is { } pause && (pause.Until is null || pause.Until > now) ? pause : null;

    public bool IsOpenAt(DateTime local) => Hours.Count == 0 || Hours.Any(hours => hours.Holds(local));

    public DateTime? OpensAfter(DateTime local) => Hours.Count == 0 ? null : Hours.Min(hours => hours.NextStart(local));

    private void Take(AreaDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);
        Name = details.Name;
        Corners = [.. details.Corners];
        Kinds = [.. details.Kinds.Distinct()];
        Hours = [.. details.Hours.OrderBy(hours => hours.Day).ThenBy(hours => hours.From)];
    }
}
