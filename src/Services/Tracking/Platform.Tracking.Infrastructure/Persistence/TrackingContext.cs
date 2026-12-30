using Microsoft.EntityFrameworkCore;
using Platform.Access;
using Platform.Persistence;
using Platform.Settings;
using Platform.Tracking.Domain;
using Platform.Tracking.Domain.Meetings;
using Platform.Tracking.Domain.Paths;
using Platform.Tracking.Domain.Shares;

namespace Platform.Tracking.Infrastructure.Persistence;

public sealed class TrackingContext(DbContextOptions<TrackingContext> options)
    : ServiceContext(options, TrackingDomain.Assembly, typeof(TrackingContext).Assembly)
{
    internal DbSet<Meeting> Meetings => Set<Meeting>();

    internal DbSet<PathPart> PathParts => Set<PathPart>();

    internal DbSet<TripShare> TripShares => Set<TripShare>();

    public Task LockAsync(Guid id, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync($"select pg_advisory_xact_lock(hashtextextended({id.ToString()}, 0))", cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasKnownSettings().HasKnownRights();
        base.OnModelCreating(modelBuilder);
    }
}
