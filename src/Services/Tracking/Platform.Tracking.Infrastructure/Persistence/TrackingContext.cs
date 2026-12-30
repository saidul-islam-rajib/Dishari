using Microsoft.EntityFrameworkCore;
using Platform.Access;
using Platform.Persistence;
using Platform.Settings;
using Platform.Tracking.Domain;

namespace Platform.Tracking.Infrastructure.Persistence;

public sealed class TrackingContext(DbContextOptions<TrackingContext> options)
    : ServiceContext(options, TrackingDomain.Assembly, typeof(TrackingContext).Assembly)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasKnownSettings().HasKnownRights();
        base.OnModelCreating(modelBuilder);
    }
}
