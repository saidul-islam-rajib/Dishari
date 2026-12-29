using Platform.Application;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Vision.Contracts.Events;

namespace Platform.Evidence.Infrastructure.Checks;

public sealed class CheckResults(EvidenceContext context, IUploadStore uploads) : ICheckResults
{
    public async Task KeepAsync(Guid uploadId, Action<Upload> change, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(change);

        if (await uploads.FindAsync(new UploadId(uploadId), cancellationToken) is { } upload)
        {
            change(upload);
            await context.SaveChangesAsync(cancellationToken);
        }
    }
}

public sealed class CheckedFileConsumer(ICheckResults results) : IEventConsumer<FileChecked>
{
    public Task HandleAsync(FileChecked integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return results.KeepAsync(
            integrationEvent.UploadId,
            upload => upload.Accept(new CheckedCopy(integrationEvent.ContentType, integrationEvent.Bytes, integrationEvent.CheckedBy)),
            cancellationToken);
    }
}

public sealed class RefusedFileConsumer(ICheckResults results) : IEventConsumer<FileRefused>
{
    public Task HandleAsync(FileRefused integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return results.KeepAsync(
            integrationEvent.UploadId,
            upload => upload.Refuse(integrationEvent.Reason, integrationEvent.CheckedBy),
            cancellationToken);
    }
}

public sealed class LockedFileConsumer(ICheckResults results, TimeProvider clock) : IEventConsumer<FileLocked>
{
    public Task HandleAsync(FileLocked integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return results.KeepAsync(
            integrationEvent.UploadId,
            upload => upload.Lock(integrationEvent.Score, integrationEvent.CheckedBy, clock.GetUtcNow()),
            cancellationToken);
    }
}
