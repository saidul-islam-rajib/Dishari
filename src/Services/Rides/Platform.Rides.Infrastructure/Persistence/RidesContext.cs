using Microsoft.EntityFrameworkCore;
using Platform.Access;
using Platform.Persistence;
using Platform.Rides.Domain;
using Platform.Rides.Domain.Areas;
using Platform.Settings;

namespace Platform.Rides.Infrastructure.Persistence;

public sealed class RidesContext(DbContextOptions<RidesContext> options)
    : ServiceContext(options, RidesDomain.Assembly, typeof(RidesContext).Assembly)
{
    internal DbSet<RideArea> RideAreas => Set<RideArea>();

    internal DbSet<KnownLicence> KnownLicences => Set<KnownLicence>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasKnownSettings().HasKnownRights();
        base.OnModelCreating(modelBuilder);
    }
}
