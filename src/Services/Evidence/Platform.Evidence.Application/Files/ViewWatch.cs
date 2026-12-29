using System.Diagnostics.Metrics;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Domain.Viewing;

namespace Platform.Evidence.Application.Files;

public interface IViewStore
{
    Task WaitForTurnAsync(Guid accountId, CancellationToken cancellationToken);

    Task<StaffViewer?> FindViewerAsync(Guid accountId, CancellationToken cancellationToken);

    Task<IReadOnlyList<StaffViewer>> ListStoppedAsync(DateTimeOffset after, CancellationToken cancellationToken);

    Task<ViewedFile?> FindViewAsync(Guid accountId, UploadId id, CancellationToken cancellationToken);

    Task<int> CountAsync(Guid accountId, DateTimeOffset after, CancellationToken cancellationToken);

    Task ForgetAsync(DateTimeOffset before, CancellationToken cancellationToken);

    void Add(StaffViewer viewer);

    void Add(ViewedFile view);
}

public sealed class ViewMeter
{
    private long _stopped;

    public ViewMeter(IMeterFactory meters)
    {
        ArgumentNullException.ThrowIfNull(meters);
        meters.Create(StorageMeter.MeterName)
            .CreateObservableCounter("platform.file_viewers_stopped", () => Volatile.Read(ref _stopped));
    }

    public void NoteStop() => Interlocked.Increment(ref _stopped);
}

public sealed class ViewWatch(
    IViewStore views,
    IUnitOfWork work,
    IAuditTrail trail,
    IIdentifierSource identifiers,
    ISettings settings,
    LocalCalendar calendar,
    ViewMeter meter,
    TimeProvider clock)
{
    public const string StoppedAction = "uploads.viewing_stopped";

    private static readonly TimeSpan _window = TimeSpan.FromHours(1);

    public async Task<Result<Unit>> CheckAsync(Guid accountId, UploadId id, CancellationToken cancellationToken)
    {
        var values = await settings.ReadAsync(cancellationToken);
        var stopLength = TimeSpan.FromHours(values.WholeNumber(EvidenceSettings.ViewStopHours));
        var hasStopped = false;
        var result = await work.ExecuteAsync<Unit>(
            async token =>
            {
                await views.WaitForTurnAsync(accountId, token);
                var now = clock.GetUtcNow();
                var viewer = await FindViewerAsync(accountId, token);

                if (viewer.FindWait(now, stopLength) is { } left)
                {
                    return Refuse(left);
                }

                var (start, limit) = ReadLimit(values, now);
                var after = viewer.CountFrom(start);
                var known = await views.FindViewAsync(accountId, id, token);

                if (known?.ViewedAt > after)
                {
                    return Unit.Value;
                }

                if (await views.CountAsync(accountId, after, token) >= limit)
                {
                    viewer.Stop(now);
                    await trail.AddAsync(
                        new AuditRecord(identifiers.Next(), now, accountId, StoppedAction, accountId.ToString(), null, []),
                        token);
                    hasStopped = true;
                    return Refuse(stopLength);
                }

                Remember(known, accountId, id, now);
                return Unit.Value;
            },
            keepChangesOnFailure: true,
            cancellationToken);

        if (hasStopped)
        {
            meter.NoteStop();
        }

        return result;
    }

    public async Task ForgetOldAsync(CancellationToken cancellationToken)
    {
        var days = (await settings.ReadAsync(cancellationToken)).WholeNumber(EvidenceSettings.ViewRecordDays);
        await views.ForgetAsync(clock.GetUtcNow().AddDays(-days), cancellationToken);
    }

    private async Task<StaffViewer> FindViewerAsync(Guid accountId, CancellationToken cancellationToken)
    {
        if (await views.FindViewerAsync(accountId, cancellationToken) is { } known)
        {
            return known;
        }

        var viewer = new StaffViewer(accountId);
        views.Add(viewer);
        return viewer;
    }

    private (DateTimeOffset After, int Limit) ReadLimit(SettingValues values, DateTimeOffset now)
    {
        var after = now - _window;
        var night = new NightHours(
            values.WholeNumber(EvidenceSettings.NightFromHour), values.WholeNumber(EvidenceSettings.NightToHour));

        if (night.FindStart(TimeZoneInfo.ConvertTime(now, calendar.Zone)) is not { } start)
        {
            return (after, values.WholeNumber(EvidenceSettings.ViewsAnHour));
        }

        return (start > after ? start.ToUniversalTime() : after, values.WholeNumber(EvidenceSettings.NightViewsAnHour));
    }

    private void Remember(ViewedFile? known, Guid accountId, UploadId id, DateTimeOffset now)
    {
        if (known is null)
        {
            views.Add(new ViewedFile(accountId, id.Value, now));
        }
        else
        {
            known.SeeAgain(now);
        }
    }

    private static Error Refuse(TimeSpan left) => new(
        UploadErrorCodes.ViewingStopped,
        ErrorKind.Limited,
        details: new Dictionary<string, object> { ["hours"] = (int)Math.Ceiling(left.TotalHours) });
}
