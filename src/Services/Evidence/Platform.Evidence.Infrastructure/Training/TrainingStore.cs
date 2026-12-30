using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Evidence.Application.Training;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Training;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Persistence;

namespace Platform.Evidence.Infrastructure.Training;

public sealed class TrainingStore(EvidenceContext context) : ITrainingStore
{
    public Task<TrainingPicture?> FindAsync(TrainingPictureId id, CancellationToken cancellationToken) =>
        context.TrainingPictures.FirstOrDefaultAsync(picture => picture.Id == id, cancellationToken);

    public Task<Report?> FindReportOfAsync(Guid fileId, CancellationToken cancellationToken) =>
        context.Reports.AsNoTracking()
            .Where(report => report.Files.Contains(fileId))
            .OrderBy(report => report.SentAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<RoadSquare>> OpenSquaresAsync(
        IReadOnlyCollection<RoadSquare> chosen, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chosen);

        foreach (var square in chosen.OrderBy(square => square.Key, StringComparer.Ordinal))
        {
            await context.Database.ExecuteSqlAsync(
                $"INSERT INTO road_squares (key, side) VALUES ({square.Key}, {square.Side.ToString()}) ON CONFLICT DO NOTHING",
                cancellationToken);
        }

        var keys = chosen.Select(square => square.Key).ToArray();
        return await context.RoadSquares.AsNoTracking().Where(square => keys.Contains(square.Key)).ToListAsync(cancellationToken);
    }

    public Task ForgetAsync(Guid senderId, CancellationToken cancellationToken) =>
        context.TrainingPictures.Where(picture => picture.SenderId == senderId).ExecuteDeleteAsync(cancellationToken);

    public void Add(TrainingPicture picture) => context.TrainingPictures.Add(picture);
}

internal sealed class TrainingPictureMapping : IEntityTypeConfiguration<TrainingPicture>
{
    public void Configure(EntityTypeBuilder<TrainingPicture> builder)
    {
        builder.Property(picture => picture.Origin).HasConversion<string>();
        builder.Property(picture => picture.Side).HasConversion<string>();
        builder.Property(picture => picture.State).HasConversion<string>();
        builder.Property(picture => picture.Marking!).HasJson();
        builder.HasIndex(picture => picture.SenderId);
        builder.HasIndex(picture => new { picture.State, picture.AddedAt });
    }
}

internal sealed class RoadSquareMapping : IEntityTypeConfiguration<RoadSquare>
{
    public void Configure(EntityTypeBuilder<RoadSquare> builder)
    {
        builder.HasKey(square => square.Key);
        builder.Property(square => square.Side).HasConversion<string>();
    }
}
