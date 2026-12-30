using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Evidence.Application.Training;
using Platform.Evidence.Domain.Training;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Persistence;

namespace Platform.Evidence.Infrastructure.Training;

public sealed class SetStore(EvidenceContext context) : ISetStore
{
    public Task WaitForTurnAsync(CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({"training sets"}, 0))", cancellationToken);

    public async Task<IReadOnlyList<TrainingPicture>> ListReadyAsync(CancellationToken cancellationToken) =>
        await context.TrainingPictures.FromSql(
            $"""
            SELECT picture.*, picture.xmin
            FROM training_pictures AS picture
            JOIN uploads AS upload ON upload.id = picture.id AND upload.state = 'Checked' AND upload.hidden_at IS NULL
            WHERE picture.state = 'Marked' AND picture.side <> 'Border'
            """).AsNoTracking().ToListAsync(cancellationToken);

    public async Task<int> FindLastNumberAsync(CancellationToken cancellationToken) =>
        await context.TrainingSets.MaxAsync(set => (int?)set.Number, cancellationToken) ?? 0;

    public Task<int?> FindSameAsync(string fingerprint, CancellationToken cancellationToken) =>
        context.TrainingSets
            .Where(set => set.Fingerprint == fingerprint)
            .Select(set => (int?)set.Number)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<StoredSet>> ListAsync(int? before, int size, CancellationToken cancellationToken)
    {
        var sets = await context.TrainingSets.AsNoTracking()
            .Where(set => before == null || set.Number < before)
            .OrderByDescending(set => set.Number)
            .Take(size)
            .ToListAsync(cancellationToken);
        var ids = sets.Select(set => set.Id.Value).ToArray();
        var left = await context.SetPictures
            .Where(picture => ids.Contains(picture.SetId))
            .GroupBy(picture => picture.SetId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Key, group => group.Count, cancellationToken);
        return [.. sets.Select(set => new StoredSet(set, left.GetValueOrDefault(set.Id.Value)))];
    }

    public Task<TrainingSet?> FindAsync(int number, CancellationToken cancellationToken) =>
        context.TrainingSets.AsNoTracking().FirstOrDefaultAsync(set => set.Number == number, cancellationToken);

    public async Task<IReadOnlyList<SetFile>> ListFilesAsync(TrainingSetId id, CancellationToken cancellationToken)
    {
        var pictures = await context.SetPictures.AsNoTracking()
            .Where(picture => picture.SetId == id.Value)
            .OrderBy(picture => picture.PictureId)
            .ToListAsync(cancellationToken);
        var ids = pictures.Select(picture => new UploadId(picture.PictureId)).ToArray();
        var uploads = await context.Uploads.AsNoTracking()
            .Where(upload => ids.Contains(upload.Id) && upload.State == UploadState.Checked && upload.HiddenAt == null)
            .ToListAsync(cancellationToken);
        return [.. pictures.Join(
            uploads,
            picture => picture.PictureId,
            upload => upload.Id.Value,
            (picture, upload) => new SetFile(picture.PictureId, upload.FileKey, picture.Side, picture.Marking))];
    }

    public void Add(TrainingSet set, IReadOnlyCollection<SetPicture> pictures)
    {
        context.TrainingSets.Add(set);
        context.SetPictures.AddRange(pictures);
    }
}

internal sealed class TrainingSetMapping : IEntityTypeConfiguration<TrainingSet>
{
    public void Configure(EntityTypeBuilder<TrainingSet> builder)
    {
        builder.Property(set => set.Names).HasJson();
        builder.Property(set => set.Counts).HasJson();
        builder.HasIndex(set => set.Number).IsUnique();
        builder.HasIndex(set => set.Fingerprint).IsUnique();
    }
}

internal sealed class SetPictureMapping : IEntityTypeConfiguration<SetPicture>
{
    public void Configure(EntityTypeBuilder<SetPicture> builder)
    {
        builder.HasKey(picture => new { picture.SetId, picture.PictureId });
        builder.Property(picture => picture.Side).HasConversion<string>();
        builder.Property(picture => picture.Marking).HasJson();
        builder.HasIndex(picture => picture.SenderId);
    }
}
