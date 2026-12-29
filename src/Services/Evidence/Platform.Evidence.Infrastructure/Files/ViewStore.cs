using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Domain.Viewing;
using Platform.Evidence.Infrastructure.Persistence;

namespace Platform.Evidence.Infrastructure.Files;

internal sealed class ViewStore(EvidenceContext context) : IViewStore
{
    public Task WaitForTurnAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({$"view {accountId}"}, 0))", cancellationToken);

    public Task<StaffViewer?> FindViewerAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.StaffViewers.SingleOrDefaultAsync(viewer => viewer.AccountId == accountId, cancellationToken);

    public async Task<IReadOnlyList<StaffViewer>> ListStoppedAsync(
        DateTimeOffset after, CancellationToken cancellationToken) =>
        await context.StaffViewers.AsNoTracking()
            .Where(viewer => viewer.StoppedAt > after)
            .OrderBy(viewer => viewer.StoppedAt)
            .ToListAsync(cancellationToken);

    public Task<ViewedFile?> FindViewAsync(Guid accountId, UploadId id, CancellationToken cancellationToken) =>
        context.ViewedFiles.SingleOrDefaultAsync(
            view => view.AccountId == accountId && view.UploadId == id.Value, cancellationToken);

    public Task<int> CountAsync(Guid accountId, DateTimeOffset after, CancellationToken cancellationToken) =>
        context.ViewedFiles.CountAsync(view => view.AccountId == accountId && view.ViewedAt > after, cancellationToken);

    public Task ForgetAsync(DateTimeOffset before, CancellationToken cancellationToken) =>
        context.ViewedFiles.Where(view => view.ViewedAt <= before).ExecuteDeleteAsync(cancellationToken);

    public void Add(StaffViewer viewer) => context.StaffViewers.Add(viewer);

    public void Add(ViewedFile view) => context.ViewedFiles.Add(view);
}

internal sealed class StaffViewerMapping : IEntityTypeConfiguration<StaffViewer>
{
    public void Configure(EntityTypeBuilder<StaffViewer> builder)
    {
        builder.HasKey(viewer => viewer.AccountId);
        builder.Property(viewer => viewer.AccountId).ValueGeneratedNever();
    }
}

internal sealed class ViewedFileMapping : IEntityTypeConfiguration<ViewedFile>
{
    public void Configure(EntityTypeBuilder<ViewedFile> builder)
    {
        builder.HasKey(view => new { view.AccountId, view.UploadId });
        builder.HasIndex(view => new { view.AccountId, view.ViewedAt });
        builder.HasIndex(view => view.ViewedAt);
    }
}
