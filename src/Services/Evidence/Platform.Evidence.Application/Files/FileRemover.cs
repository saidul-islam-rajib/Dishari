using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Files;

public sealed record FileAges(
    DateTimeOffset OpenBefore, DateTimeOffset PicturesBefore, DateTimeOffset VideosBefore, DateTimeOffset FirstCopiesBefore);

public sealed record WaitingFiles(int Late, int Unchecked, int Locked);

public interface IRemovalList
{
    Task MarkDueAsync(FileAges ages, CancellationToken cancellationToken);

    Task<IReadOnlyList<UploadId>> ListAsync(FileAges ages, int size, CancellationToken cancellationToken);

    Task<WaitingFiles> CountAsync(FileAges ages, DateTimeOffset receivedBefore, CancellationToken cancellationToken);
}

public sealed class FileRemover(
    IRemovalList list, IUploadStore uploads, IFileStore files, IUnitOfWork work, ISettings settings, TimeProvider clock)
{
    public async Task<IReadOnlyList<UploadId>> FindDueAsync(int size, CancellationToken cancellationToken)
    {
        var ages = await ReadAgesAsync(cancellationToken);
        await list.MarkDueAsync(ages, cancellationToken);
        return await list.ListAsync(ages, size, cancellationToken);
    }

    public async Task<WaitingFiles> CountWaitingAsync(TimeSpan checkedWithin, CancellationToken cancellationToken) =>
        await list.CountAsync(await ReadAgesAsync(cancellationToken), clock.GetUtcNow() - checkedWithin, cancellationToken);

    public Task<Result<Unit>> RemoveAsync(UploadId id, CancellationToken cancellationToken) => work.ExecuteAsync<Unit>(
        async token =>
        {
            if (await uploads.FindAsync(id, token) is not { } upload)
            {
                return new Error(UploadErrorCodes.Unknown, ErrorKind.NotFound);
            }

            if (upload.State == UploadState.Locked)
            {
                await files.LockAsync(FilePlace.Incoming, upload.FileKey, token);
                await files.DeleteAsync(FilePlace.Checked, upload.FileKey, token);
                upload.PutAway(clock.GetUtcNow());
                return Unit.Value;
            }

            await files.DeleteAsync(FilePlace.Incoming, upload.FileKey, token);

            if (upload.State != UploadState.Leaving)
            {
                upload.LoseFirstCopy(clock.GetUtcNow());
                return Unit.Value;
            }

            if (upload.ReceivedAt is null)
            {
                await files.CancelAsync(upload.FileKey, upload.StorageName, token);
            }

            await files.DeleteAsync(FilePlace.Checked, upload.FileKey, token);
            upload.Delete(clock.GetUtcNow());
            return Unit.Value;
        },
        keepChangesOnFailure: false,
        cancellationToken);

    private async Task<FileAges> ReadAgesAsync(CancellationToken cancellationToken)
    {
        var values = await settings.ReadAsync(cancellationToken);
        var now = clock.GetUtcNow();
        return new FileAges(
            now.AddHours(-values.WholeNumber(EvidenceSettings.OpenHours)),
            now.AddDays(-values.WholeNumber(EvidenceSettings.PictureDays)),
            now.AddDays(-values.WholeNumber(EvidenceSettings.VideoDays)),
            now.AddDays(-values.WholeNumber(EvidenceSettings.FirstCopyDays)));
    }
}
