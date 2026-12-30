using Platform.Application;
using Platform.Domain;
using Platform.Support.Domain.Offices;

namespace Platform.Support.Application.Offices;

public sealed class OfficeTimes(IOfficeStore offices, ISettings settings, LocalCalendar calendar, TimeProvider clock)
{
    public async Task<TimeSpan> ReadLengthAsync(CancellationToken cancellationToken) =>
        TimeSpan.FromMinutes((await settings.ReadAsync(cancellationToken)).WholeNumber(SupportSettings.VisitMinutes));

    public async Task<IReadOnlyList<DateTimeOffset>> ListFreeAsync(
        SupportOffice office, OfficeVisitId? except, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(office);
        var values = await settings.ReadAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, calendar.Zone).DateTime);
        var length = await ReadLengthAsync(cancellationToken);
        var earliest = now.AddMinutes(values.WholeNumber(SupportSettings.VisitNoticeMinutes));
        var booked = (await offices.ListBookedAsync(office.Id, now, cancellationToken))
            .Where(visit => visit.Id != except)
            .ToList();
        return
        [
            .. Enumerable.Range(0, values.WholeNumber(SupportSettings.VisitDaysAhead) + 1)
                .SelectMany(day => office.ListTimes(today.AddDays(day), length))
                .Select(At)
                .Where(at => at >= earliest)
                .Where(at => booked.Count(visit => visit.StartsAt < at + length && at < visit.StartsAt + length) < office.VisitsAtOnce),
        ];
    }

    public async Task<Result<Unit>> CheckFreeAsync(
        SupportOffice office, DateTimeOffset startsAt, OfficeVisitId? except, CancellationToken cancellationToken) =>
        (await ListFreeAsync(office, except, cancellationToken)).Contains(startsAt)
            ? Unit.Value
            : new Error(OfficeErrorCodes.TimeTaken, ErrorKind.Conflict, "startsAt");

    public async Task<bool> HoldsAsync(SupportOffice office, DateTimeOffset startsAt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(office);
        var local = TimeZoneInfo.ConvertTime(startsAt, calendar.Zone).DateTime;
        return office.ListTimes(DateOnly.FromDateTime(local), await ReadLengthAsync(cancellationToken)).Contains(local);
    }

    public DateTimeOffset At(DateTime local) =>
        new DateTimeOffset(local, calendar.Zone.GetUtcOffset(local)).ToUniversalTime();
}
