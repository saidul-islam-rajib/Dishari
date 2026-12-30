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

    public Task ForgetAsync(Guid senderId, CancellationToken cancellationToken) =>
        context.TrainingPictures.Where(picture => picture.SenderId == senderId).ExecuteDeleteAsync(cancellationToken);

    public void Add(TrainingPicture picture) => context.TrainingPictures.Add(picture);
}

internal sealed class TrainingPictureMapping : IEntityTypeConfiguration<TrainingPicture>
{
    public void Configure(EntityTypeBuilder<TrainingPicture> builder)
    {
        builder.Property(picture => picture.Origin).HasConversion<string>();
        builder.Property(picture => picture.State).HasConversion<string>();
        builder.Property(picture => picture.Marking!).HasJson();
        builder.HasIndex(picture => picture.SenderId);
        builder.HasIndex(picture => new { picture.State, picture.AddedAt });
    }
}
