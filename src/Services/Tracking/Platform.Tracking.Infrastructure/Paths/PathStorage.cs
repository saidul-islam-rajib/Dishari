using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Application;
using Platform.Persistence;
using Platform.Tracking.Application;
using Platform.Tracking.Application.Paths;
using Platform.Tracking.Domain.Paths;
using Platform.Tracking.Infrastructure.Persistence;
using Platform.Tracking.Infrastructure.Places;
using StackExchange.Redis;

namespace Platform.Tracking.Infrastructure.Paths;

public sealed class PathOptions
{
    public const string Section = "Paths";

    [Required]
    public TimeSpan? WaitsFor { get; set; }
}

public sealed class PathStore(TrackingContext context) : IPathStore
{
    public async Task<IReadOnlyList<PathPart>> ListAsync(Guid tripId, CancellationToken cancellationToken) =>
        await context.PathParts.AsNoTracking().Where(part => part.TripId == tripId).OrderBy(part => part.SavedAt).ToListAsync(cancellationToken);

    public void Add(PathPart part) => context.PathParts.Add(part);

    public Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.PathParts.Where(part => part.CustomerId == accountId || part.RiderId == accountId).ExecuteDeleteAsync(cancellationToken);
}

internal sealed class RedisPathBook(PlaceDatabase places, PathOptions options) : IPathBook
{
    private const string OnePath = "places:path";

    public async Task<long> AddAsync(Guid tripId, PathPoint point, CancellationToken cancellationToken) =>
        await places.TryAsync(async database =>
        {
            var step = database.CreateTransaction();
            var length = step.ListRightPushAsync(KeyOf(tripId), JsonSerializer.Serialize(point));
            _ = step.KeyExpireAsync(KeyOf(tripId), options.WaitsFor);
            return await step.ExecuteAsync() ? await length : 0;
        });

    public async Task<IReadOnlyList<PathPoint>> ReadAsync(Guid tripId, CancellationToken cancellationToken) =>
        await places.TryAsync<IReadOnlyList<PathPoint>>(async database =>
            [.. (await database.ListRangeAsync(KeyOf(tripId))).Select(text => JsonSerializer.Deserialize<PathPoint>(text.ToString())!)]) ?? [];

    public Task CutAsync(Guid tripId, int count, CancellationToken cancellationToken) =>
        places.TryAsync(async database =>
        {
            await database.ListTrimAsync(KeyOf(tripId), count, -1);
            return true;
        });

    private static RedisKey KeyOf(Guid tripId) => $"{OnePath}:{tripId}";
}

internal sealed class PathCleaner(TrackingContext context, ISettings settings, TimeProvider clock) : ICleaner
{
    public async Task CleanAsync(CancellationToken cancellationToken)
    {
        var days = (await settings.ReadAsync(cancellationToken)).WholeNumber(TrackingSettings.PathDays);
        var old = clock.GetUtcNow().AddDays(-days);
        await context.PathParts.Where(part => part.SavedAt < old).ExecuteDeleteAsync(cancellationToken);
    }
}

internal sealed class PathPartMapping : IEntityTypeConfiguration<PathPart>
{
    public void Configure(EntityTypeBuilder<PathPart> builder)
    {
        builder.Property(part => part.Points).HasJson();
        builder.HasIndex(part => part.TripId);
        builder.HasIndex(part => part.CustomerId);
        builder.HasIndex(part => part.RiderId);
        builder.HasIndex(part => part.SavedAt);
    }
}
