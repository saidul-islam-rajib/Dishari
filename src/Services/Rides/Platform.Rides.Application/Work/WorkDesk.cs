using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Rides.Application.Areas;
using Platform.Rides.Application.Fines;
using Platform.Rides.Domain.Work;

namespace Platform.Rides.Application.Work;

public sealed record OwnWork(
    WorkState State,
    DateTimeOffset? PausedUntil,
    string? Kind,
    int WorkedMinutes,
    DateTimeOffset? RestsUntil,
    WorkChoices Choices,
    bool CanChooseWomen,
    Place? Home,
    int TripsHomeLeft);

public sealed class WorkDesk(
    IWorkStore store, FineDesk fines, IRideKinds kinds, ISettings settings, ICurrentUser user, LocalCalendar calendar, TimeProvider clock)
{
    public DateTimeOffset Now { get; } = clock.GetUtcNow();

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(Now, calendar.Zone).DateTime);

    public async Task<WorkLimits> ReadLimitsAsync(CancellationToken cancellationToken)
    {
        var values = await settings.ReadAsync(cancellationToken);
        return new WorkLimits(
            TimeSpan.FromHours(values.WholeNumber(RideSettings.WarnHours)),
            TimeSpan.FromHours(values.WholeNumber(RideSettings.MostHours)),
            TimeSpan.FromHours(values.WholeNumber(RideSettings.RestHours)));
    }

    public async Task<Result<Rider>> TakeAsync(CancellationToken cancellationToken)
    {
        var account = user.AccountId!.Value;
        await store.LockAsync(account, cancellationToken);
        return await store.FindAsync(account, cancellationToken) is { } rider && rider.Standing.AllowsOn(Today)
            ? rider
            : new Error(WorkErrorCodes.NotAllowed, ErrorKind.Forbidden);
    }

    public Task<DateTimeOffset?> FindPauseEndAsync(CancellationToken cancellationToken) =>
        fines.FindPauseEndAsync(user.AccountId!.Value, cancellationToken);

    public async Task<OwnWork> DescribeAsync(Rider? rider, CancellationToken cancellationToken)
    {
        var limits = await ReadLimitsAsync(cancellationToken);
        var most = (await settings.ReadAsync(cancellationToken)).WholeNumber(RideSettings.TripsHomeADay);

        if (rider is null)
        {
            return new OwnWork(WorkState.NotAllowed, null, null, 0, null, new WorkChoices(), false, null, most);
        }

        var state = rider.StateAt(Now, Today, limits);
        return new OwnWork(
            state,
            await FindPauseEndAsync(cancellationToken),
            kinds.FindKind(rider.Standing.Vehicle),
            (int)rider.WorkedAt(Now, limits).TotalMinutes,
            state == WorkState.MustRest ? rider.RestsUntil(limits) : null,
            rider.Choices,
            rider.Standing.IsWoman == true,
            rider.Home?.Goal,
            Math.Max(0, most - (rider.Home?.UsedOn(Today) ?? 0)));
    }
}

public static class KindFinding
{
    public static string? FindKind(this IRideKinds kinds, string? vehicle)
    {
        ArgumentNullException.ThrowIfNull(kinds);
        return kinds.All.FirstOrDefault(kind => vehicle is not null && kind.Vehicles.Contains(vehicle))?.Key;
    }
}
