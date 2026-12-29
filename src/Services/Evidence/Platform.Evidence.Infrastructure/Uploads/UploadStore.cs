using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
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

    public void Add(Upload upload) => context.Uploads.Add(upload);

    public void Add(UploadPart part) => context.UploadParts.Add(part);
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
