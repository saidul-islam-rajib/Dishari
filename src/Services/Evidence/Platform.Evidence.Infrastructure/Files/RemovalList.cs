using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Persistence;

namespace Platform.Evidence.Infrastructure.Files;

internal sealed class RemovalList(EvidenceContext context) : IRemovalList
{
    public Task MarkDueAsync(FileAges ages, CancellationToken cancellationToken) => context.Uploads
        .Where(upload => (upload.State == UploadState.Open && upload.StartedAt <= ages.OpenBefore)
            || (upload.State == UploadState.Received && upload.ReceivedAt <= ages.FirstCopiesBefore)
            || ((upload.State == UploadState.Received || upload.State == UploadState.Checked)
                && upload.ProvesHoleId == null
                && !upload.Teaches
                && ((upload.Plan.Kind == FileKind.Picture && upload.KeptSince <= ages.PicturesBefore)
                    || (upload.Plan.Kind == FileKind.Video && upload.KeptSince <= ages.VideosBefore))))
        .ExecuteUpdateAsync(change => change.SetProperty(upload => upload.State, UploadState.Leaving), cancellationToken);

    public async Task<IReadOnlyList<UploadId>> ListAsync(FileAges ages, int size, CancellationToken cancellationToken) =>
        await context.Uploads
            .Where(IsDue(ages))
            .OrderBy(_ => EF.Functions.Random())
            .Take(size)
            .Select(upload => upload.Id)
            .ToListAsync(cancellationToken);

    public async Task<WaitingFiles> CountAsync(
        FileAges ages, DateTimeOffset receivedBefore, CancellationToken cancellationToken) => new(
        await context.Uploads.CountAsync(IsDue(ages), cancellationToken),
        await context.Uploads.CountAsync(
            upload => upload.State == UploadState.Received && upload.ReceivedAt <= receivedBefore, cancellationToken),
        await context.Uploads.CountAsync(upload => upload.State == UploadState.Locked, cancellationToken));

    private static Expression<Func<Upload, bool>> IsDue(FileAges ages) => upload =>
        upload.State == UploadState.Leaving
        || (upload.State == UploadState.Locked && upload.PutAwayAt == null)
        || (upload.State == UploadState.Checked
            && upload.FirstCopyGoneAt == null
            && upload.ReceivedAt <= ages.FirstCopiesBefore);
}
