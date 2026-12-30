using Platform.Application;
using Platform.Dangers;
using Platform.Rides.Domain.Areas;

namespace Platform.Rides.Application.Areas;

public enum DoorState
{
    Open,
    Off,
    NoLicence,
    NotHere,
    Paused,
    Closed,
}

public sealed record Door(DoorState State, RideArea? Area = null, DateTimeOffset? OpensAt = null, string? Note = null)
{
    public bool IsOpen => State == DoorState.Open;
}

public sealed record LicenceNeed(bool IsNeeded);

public sealed class RideDoor(
    IAreaStore areas, ISettings settings, LicenceNeed licence, LocalCalendar calendar, TimeProvider clock)
{
    public const string Service = "rides";

    public async Task<IReadOnlyDictionary<string, Door>> LookAsync(
        IEnumerable<string> kinds, Place place, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(kinds);
        var closed = await FindClosedAsync(cancellationToken);
        var here = closed is null
            ? (await areas.ListAsync(cancellationToken)).Where(area => area.Holds(place)).OrderBy(area => area.SquareMetres()).ToList()
            : [];
        return kinds.ToDictionary(kind => kind, kind => closed ?? LookAt(here.Find(area => area.Kinds.Contains(kind))));
    }

    private async Task<Door?> FindClosedAsync(CancellationToken cancellationToken)
    {
        if (!(await settings.ReadAsync(cancellationToken)).Switch(RideSettings.AreOpen))
        {
            return new Door(DoorState.Off);
        }

        if (!licence.IsNeeded)
        {
            return null;
        }

        var known = await areas.FindLicenceAsync(Service, cancellationToken);
        return known?.AllowsOn(DateOnly.FromDateTime(ToLocal(clock.GetUtcNow()))) == true ? null : new Door(DoorState.NoLicence);
    }

    private Door LookAt(RideArea? area)
    {
        if (area is null)
        {
            return new Door(DoorState.NotHere);
        }

        var now = clock.GetUtcNow();

        if (area.PauseAt(now) is { } pause)
        {
            return new Door(DoorState.Paused, area, pause.Until, pause.Note);
        }

        var local = ToLocal(now);
        return area.IsOpenAt(local)
            ? new Door(DoorState.Open, area)
            : new Door(DoorState.Closed, area, FromLocal(area.OpensAfter(local)));
    }

    private DateTime ToLocal(DateTimeOffset at) => TimeZoneInfo.ConvertTime(at, calendar.Zone).DateTime;

    private DateTimeOffset? FromLocal(DateTime? local) =>
        local is { } at ? new DateTimeOffset(at, calendar.Zone.GetUtcOffset(at)).ToUniversalTime() : null;
}
