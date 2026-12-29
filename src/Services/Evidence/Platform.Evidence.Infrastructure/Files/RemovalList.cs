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
            || (upload.State == UploadState.Received
                && upload.ProvesHoleId == null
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

    public Task<int> CountAsync(FileAges ages, CancellationToken cancellationToken) =>
        context.Uploads.CountAsync(IsDue(ages), cancellationToken);

    private static Expression<Func<Upload, bool>> IsDue(FileAges ages) => upload =>
        upload.State == UploadState.Leaving
        || (upload.State == UploadState.Received
            && upload.FirstCopyGoneAt == null
            && upload.ReceivedAt <= ages.FirstCopiesBefore);
}
