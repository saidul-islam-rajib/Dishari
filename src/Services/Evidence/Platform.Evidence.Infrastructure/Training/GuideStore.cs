using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Evidence.Application.Training;
using Platform.Evidence.Domain.Training;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Persistence;

namespace Platform.Evidence.Infrastructure.Training;

internal sealed class GuideStore(EvidenceContext context) : IGuideStore
{
    public async Task<IReadOnlyList<GuideExample>> ListAsync(CancellationToken cancellationToken)
    {
        var pictures = await context.GuidePictures.AsNoTracking()
            .OrderBy(picture => picture.AddedAt)
            .ToListAsync(cancellationToken);
        var ids = pictures.Select(picture => new UploadId(picture.PictureId.Value)).ToArray();
        var shown = await context.Uploads.AsNoTracking()
            .Where(upload => ids.Contains(upload.Id) && upload.State == UploadState.Checked && upload.HiddenAt == null)
            .Select(upload => upload.Id)
            .ToListAsync(cancellationToken);
        return
        [
            .. pictures
                .Where(picture => shown.Contains(new UploadId(picture.PictureId.Value)))
                .Select(picture => new GuideExample(picture.Kind, picture.PictureId.Value)),
        ];
    }

    public Task<GuidePicture?> FindAsync(string kind, TrainingPictureId id, CancellationToken cancellationToken) =>
        context.GuidePictures.FirstOrDefaultAsync(picture => picture.Kind == kind && picture.PictureId == id, cancellationToken);

    public Task<bool> HoldsAsync(TrainingPictureId id, CancellationToken cancellationToken) =>
        context.GuidePictures.AnyAsync(picture => picture.PictureId == id, cancellationToken);

    public Task<int> CountAsync(string kind, CancellationToken cancellationToken) =>
        context.GuidePictures.CountAsync(picture => picture.Kind == kind, cancellationToken);

    public void Add(GuidePicture picture) => context.GuidePictures.Add(picture);

    public void Remove(GuidePicture picture) => context.GuidePictures.Remove(picture);
}

internal sealed class GuidePictureMapping : IEntityTypeConfiguration<GuidePicture>
{
    private const int LongestKind = 64;

    public void Configure(EntityTypeBuilder<GuidePicture> builder)
    {
        builder.HasKey(picture => new { picture.Kind, picture.PictureId });
        builder.Property(picture => picture.Kind).HasMaxLength(LongestKind);
        builder.HasOne<TrainingPicture>().WithMany().HasForeignKey(picture => picture.PictureId).OnDelete(DeleteBehavior.Cascade);
    }
}
