using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Persistence;

namespace Platform.Evidence.Infrastructure.Uploads;

internal sealed class UploadStore(EvidenceContext context) : IUploadStore
{
    public Task<Upload?> FindAsync(UploadId id, CancellationToken cancellationToken) =>
        context.Uploads.FirstOrDefaultAsync(upload => upload.Id == id, cancellationToken);

    public async Task<IReadOnlyList<UploadPart>> ListPartsAsync(UploadId id, CancellationToken cancellationToken) =>
        await context.UploadParts.Where(part => part.UploadId == id).ToListAsync(cancellationToken);

    public Task<UploadPart?> FindPartAsync(UploadId id, int number, CancellationToken cancellationToken) =>
        context.UploadParts.FirstOrDefaultAsync(part => part.UploadId == id && part.Number == number, cancellationToken);

    public Task WaitForTurnAsync(string name, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({name}, 0))", cancellationToken);

    public async Task<IReadOnlyList<DateTimeOffset>> ListStartsAsync(
        Guid ownerId, IReadOnlyCollection<FileKind> kinds, DateTimeOffset since, CancellationToken cancellationToken) =>
        await context.Uploads
            .Where(upload => upload.OwnerId == ownerId && upload.StartedAt > since && kinds.Contains(upload.Plan.Kind))
            .OrderBy(upload => upload.StartedAt)
            .Select(upload => upload.StartedAt)
            .ToListAsync(cancellationToken);

    public Task<bool> WasSentAsync(Upload upload, CancellationToken cancellationToken) =>
        context.Uploads.AnyAsync(
            other => other.Id != upload.Id
                && other.State != UploadState.Open
                && other.Plan.Fingerprint == upload.Plan.Fingerprint,
            cancellationToken);

    public void Add(Upload upload) => context.Uploads.Add(upload);

    public void Add(UploadPart part) => context.UploadParts.Add(part);
}

internal sealed class StorageLedger(EvidenceContext context) : IStorageLedger
{
    public Task<long> SumBytesAsync(CancellationToken cancellationToken) =>
        context.Uploads.SumAsync(upload => upload.KeptBytes, cancellationToken);
}

internal sealed class UploadMapping : IEntityTypeConfiguration<Upload>
{
    public void Configure(EntityTypeBuilder<Upload> builder)
    {
        builder.ComplexProperty(upload => upload.Plan, plan =>
        {
            plan.Property(part => part.Kind).HasConversion<string>();
            plan.Property(part => part.Fingerprint).HasMaxLength(Fingerprint.Length);
            plan.Ignore(part => part.Parts);
        });
        builder.Property(upload => upload.State).HasConversion<string>();
        builder.Ignore(upload => upload.FileKey);
        builder.HasIndex(upload => new { upload.OwnerId, upload.StartedAt });
    }
}

internal sealed class UploadPartMapping : IEntityTypeConfiguration<UploadPart>
{
    public void Configure(EntityTypeBuilder<UploadPart> builder)
    {
        builder.HasKey(part => new { part.UploadId, part.Number });
        builder.HasOne<Upload>().WithMany().HasForeignKey(part => part.UploadId);
        builder.Property(part => part.Fingerprint).HasMaxLength(Fingerprint.Length);
    }
}
