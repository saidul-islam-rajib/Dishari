using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Dangers.Catalog;
using Platform.Evidence.Application.Rides;
using Platform.Evidence.Domain.Finds;
using Platform.Evidence.Domain.Rides;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Persistence;

namespace Platform.Evidence.Infrastructure.Rides;

public sealed class RideStore(EvidenceContext context) : IRideStore
{
    public Task WaitForTurnAsync(Guid collectorId, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({$"ride {collectorId}"}, 0))", cancellationToken);

    public Task<Ride?> FindAsync(RideId id, CancellationToken cancellationToken) =>
        context.Rides.FirstOrDefaultAsync(ride => ride.Id == id, cancellationToken);

    public Task<Ride?> FindOfVideoAsync(Guid collectorId, Guid videoId, CancellationToken cancellationToken) =>
        context.Rides
            .Where(ride => ride.CollectorId == collectorId && ride.VideoIds.Contains(videoId))
            .OrderBy(ride => ride.SentAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<RideView>> ListOfAsync(
        Guid collectorId, Guid? after, int size, CancellationToken cancellationToken)
    {
        var own = context.Rides.Where(ride => ride.CollectorId == collectorId);
        var last = after is { } id ? new RideId(id) : default;
        return await own
            .Where(ride => after == null || own.Any(other => other.Id == last && other.SentAt > ride.SentAt))
            .OrderByDescending(ride => ride.SentAt)
            .Take(size)
            .Select(ride => new RideView(ride.Id.Value, ride.StartedAt, ride.EndedAt))
            .ToListAsync(cancellationToken);
    }

    public Task ForgetAsync(Guid collectorId, CancellationToken cancellationToken) =>
        context.Rides.Where(ride => ride.CollectorId == collectorId).ExecuteDeleteAsync(cancellationToken);

    public Task ForgetBeforeAsync(DateTimeOffset sentAt, CancellationToken cancellationToken) =>
        context.Rides.Where(ride => ride.SentAt <= sentAt).ExecuteDeleteAsync(cancellationToken);

    public void Add(Ride ride) => context.Rides.Add(ride);
}

internal static class RideLimitFile
{
    private const string Resource = "rides.json";

    public static RideLimits Read() => CatalogFiles.Read<RideLimits>(Assembly.GetExecutingAssembly(), Resource);
}

internal static class FindRuleFile
{
    private const string Resource = "finds.json";

    public static FindRules Read() => CatalogFiles.Read<FindRules>(Assembly.GetExecutingAssembly(), Resource);
}

internal sealed class RideMapping : IEntityTypeConfiguration<Ride>
{
    public void Configure(EntityTypeBuilder<Ride> builder)
    {
        builder.Property(ride => ride.Parts).HasJson();
        builder.Property(ride => ride.Points).HasJson();
        builder.Property(ride => ride.Bumps).HasJson();
        builder.Property(ride => ride.Lessons).HasJson();
        builder.Property(ride => ride.Finds).HasJson();
        builder.PrimitiveCollection(ride => ride.LookedVideos);
        builder.PrimitiveCollection(ride => ride.VideoIds);
        builder.HasIndex(ride => ride.VideoIds).HasMethod("gin");
        builder.HasIndex(ride => new { ride.CollectorId, ride.SentAt });
    }
}
