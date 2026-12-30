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
    private const string Waiting =
        """
        SELECT picture.id AS "Value"
        FROM training_pictures AS picture
        JOIN uploads AS upload ON upload.id = picture.id AND upload.state = 'Checked' AND upload.hidden_at IS NULL
        WHERE (picture.state = 'Waiting' OR (picture.state = 'SecondLook' AND picture.marker_id <> {0}))
            AND picture.side <> 'Border'
            AND (picture.held_until IS NULL OR picture.held_until <= {1} OR picture.holder_id = {0})
        """;

    public Task WaitForTurnAsync(Guid markerId, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({$"marks {markerId}"}, 0))", cancellationToken);

    public Task<TrainingPicture?> FindHeldAsync(Guid markerId, DateTimeOffset now, CancellationToken cancellationToken) =>
        FindFirstAsync(Waiting + " AND picture.holder_id = {0} AND picture.held_until > {1}", markerId, now, cancellationToken);

    public Task<TrainingPicture?> FindNextAsync(Guid markerId, DateTimeOffset now, CancellationToken cancellationToken) =>
        FindFirstAsync(Waiting, markerId, now, cancellationToken);

    public Task<int> CountAsync(Guid markerId, DateTimeOffset now, CancellationToken cancellationToken) =>
        Read(Waiting, markerId, now).CountAsync(cancellationToken);

    public Task<TrainingPicture?> FindAsync(TrainingPictureId id, CancellationToken cancellationToken) =>
        context.TrainingPictures.FirstOrDefaultAsync(picture => picture.Id == id, cancellationToken);

    public async Task<IReadOnlyList<TrainingPicture>> ListDisputedAsync(
        Guid? after, int size, CancellationToken cancellationToken)
    {
        var disputed = context.TrainingPictures.AsNoTracking().Where(picture => picture.State == TrainingState.Disputed);
        var last = after is { } id ? new TrainingPictureId(id) : default;
        return await disputed
            .Where(picture => after == null || context.TrainingPictures.Any(other => other.Id == last && other.MarkedAt < picture.MarkedAt))
            .OrderBy(picture => picture.MarkedAt)
            .Take(size)
            .ToListAsync(cancellationToken);
    }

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

    public async Task ForgetAsync(Guid senderId, CancellationToken cancellationToken)
    {
        await context.SetPictures.Where(picture => picture.SenderId == senderId).ExecuteDeleteAsync(cancellationToken);
        await context.TrainingPictures.Where(picture => picture.SenderId == senderId).ExecuteDeleteAsync(cancellationToken);
    }

    public void Add(TrainingPicture picture) => context.TrainingPictures.Add(picture);

    private async Task<TrainingPicture?> FindFirstAsync(
        string query, Guid markerId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var next = await Read($"{query} ORDER BY picture.added_at, picture.id LIMIT 1 FOR UPDATE OF picture SKIP LOCKED", markerId, now)
            .ToListAsync(cancellationToken);
        return next.Count == 0 ? null : await FindAsync(new TrainingPictureId(next[0]), cancellationToken);
    }

    private IQueryable<Guid> Read(string query, Guid markerId, DateTimeOffset now) =>
        context.Database.SqlQueryRaw<Guid>(query, markerId, now);
}

internal sealed class TrainingPictureMapping : IEntityTypeConfiguration<TrainingPicture>
{
    public void Configure(EntityTypeBuilder<TrainingPicture> builder)
    {
        builder.Property(picture => picture.Origin).HasConversion<string>();
        builder.Property(picture => picture.Side).HasConversion<string>();
        builder.Property(picture => picture.State).HasConversion<string>();
        builder.Property(picture => picture.Marking!).HasJson();
        builder.Property(picture => picture.SecondMarking!).HasJson();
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
