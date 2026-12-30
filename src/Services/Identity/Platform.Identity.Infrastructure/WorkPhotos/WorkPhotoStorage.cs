using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Identity.Application.WorkPhotos;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.WorkPhotos;
using Platform.Identity.Infrastructure.Persistence;

namespace Platform.Identity.Infrastructure.WorkPhotos;

internal sealed class WorkPhotoStore(IdentityContext context) : IWorkPhotoStore
{
    public async Task<WorkPhoto?> FindAsync(Guid accountId, CancellationToken cancellationToken) =>
        await context.WorkPhotos.FindAsync([new WorkPhotoId(accountId)], cancellationToken);

    public async Task<IReadOnlyList<WorkPhoto>> ListWaitingAsync(int most, CancellationToken cancellationToken) =>
        await context.WorkPhotos.AsNoTracking()
            .Where(photo => photo.State == WorkPhotoState.Waiting)
            .OrderBy(photo => photo.SentAt).ThenBy(photo => photo.Id)
            .Take(most).ToListAsync(cancellationToken);

    public async Task RemovePictureAsync(PaperPictureId id, CancellationToken cancellationToken) =>
        await context.PaperPictures.Where(picture => picture.Id == id).ExecuteDeleteAsync(cancellationToken);

    public async Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var id = new WorkPhotoId(accountId);
        await context.WorkPhotos.Where(photo => photo.Id == id).ExecuteDeleteAsync(cancellationToken);
        await context.WorkPhotos.Where(photo => photo.DecidedBy == accountId)
            .ExecuteUpdateAsync(photo => photo.SetProperty(entity => entity.DecidedBy, (Guid?)null), cancellationToken);
    }

    public void Add(WorkPhoto photo) => context.WorkPhotos.Add(photo);

    public void Remove(WorkPhoto photo) => context.WorkPhotos.Remove(photo);
}

internal sealed class WorkPhotoMapping : IEntityTypeConfiguration<WorkPhoto>
{
    public void Configure(EntityTypeBuilder<WorkPhoto> builder)
    {
        builder.Property(photo => photo.State).HasConversion<string>();
        builder.HasIndex(photo => new { photo.State, photo.SentAt });
        builder.Ignore(photo => photo.AccountId);
        builder.Ignore(photo => photo.IsOff);
    }
}
