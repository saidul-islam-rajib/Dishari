using Platform.Application;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Contracts.Events;
using Platform.Evidence.Domain.Rides;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Rides;

public sealed class RideVideos(IRideStore rides, IReportStore reports, IUploadStore uploads, IEventPublisher publisher)
{
    public async Task AskAsync(Ride ride, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ride);

        foreach (var upload in await reports.ListFilesAsync(ride.VideoIds, cancellationToken))
        {
            await AskAsync(ride, upload, cancellationToken);
        }
    }

    public async Task AskAsync(Guid uploadId, CancellationToken cancellationToken)
    {
        if (await uploads.FindAsync(new UploadId(uploadId), cancellationToken) is not { Plan.Kind: FileKind.Video, OwnerId: { } owner } upload)
        {
            return;
        }

        await rides.WaitForTurnAsync(owner, cancellationToken);

        if (await rides.FindOfVideoAsync(owner, uploadId, cancellationToken) is { } ride)
        {
            await AskAsync(ride, upload, cancellationToken);
        }
    }

    private async Task AskAsync(Ride ride, Upload upload, CancellationToken cancellationToken)
    {
        if (upload.State != UploadState.Checked || upload.OwnerId != ride.CollectorId)
        {
            return;
        }

        var wanted = ride.ListWanted(upload.Id.Value);

        if (wanted.Count > 0)
        {
            await publisher.PublishAsync(
                new PicturesWanted(upload.Id.Value, [.. wanted.Select(picture => new PictureMoment(picture.Id, picture.AtMs))]),
                upload.Id.Value.ToString());
        }
    }
}
