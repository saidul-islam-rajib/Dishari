using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Application.Senders;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Uploads;

public sealed class UploadLimits(
    IUploadStore uploads,
    SenderCheck senders,
    IPermissionChecker permissions,
    StorageRoom room,
    ISettings settings,
    TimeProvider clock)
{
    private const long Megabyte = 1024 * 1024;

    private static readonly TimeSpan _window = TimeSpan.FromHours(24);

    public async Task<Result<Unit>> CheckAsync(Guid ownerId, UploadPlan plan, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var values = await settings.ReadAsync(cancellationToken);
        var isStaff = await permissions.IsAllowedAsync(ownerId, Permissions.RecordRides, cancellationToken);
        var (size, count) = (isStaff, plan.Kind) switch
        {
            (true, _) => (EvidenceSettings.StaffMegabytes, EvidenceSettings.StaffADay),
            (_, FileKind.Picture) => (EvidenceSettings.PictureMegabytes, EvidenceSettings.PicturesADay),
            _ => (EvidenceSettings.VideoMegabytes, EvidenceSettings.VideosADay),
        };
        var megabytes = values.WholeNumber(size);

        if (plan.Bytes > megabytes * Megabyte)
        {
            return new Error(
                UploadErrorCodes.TooLarge,
                ErrorKind.Invalid,
                details: new Dictionary<string, object> { ["megabytes"] = megabytes });
        }

        if ((await room.MeasureAsync(cancellationToken)).Level == StorageLevel.Paused)
        {
            return new Error(UploadErrorCodes.Paused, ErrorKind.Unavailable);
        }

        await uploads.WaitForTurnAsync(ownerId.ToString(), cancellationToken);
        var countsAll = isStaff;
        var limit = values.WholeNumber(count);
        var now = clock.GetUtcNow();

        if ((await senders.ReadStandingAsync(ownerId, cancellationToken)).HasUploadLimit)
        {
            limit = Math.Min(limit, values.WholeNumber(EvidenceSettings.LimitedUploads));
            countsAll = true;
        }

        FileKind[] kinds = countsAll ? Enum.GetValues<FileKind>() : [plan.Kind];
        var starts = await uploads.ListStartsAsync(ownerId, kinds, now - _window, cancellationToken);

        if (starts.Count < limit)
        {
            return Unit.Value;
        }

        var free = starts[^limit] + _window - now;
        return new Error(
            UploadErrorCodes.TooMany,
            ErrorKind.Limited,
            details: new Dictionary<string, object> { ["limit"] = limit, ["hours"] = (int)Math.Ceiling(free.TotalHours) });
    }
}
