using Microsoft.EntityFrameworkCore;
using Platform.Access;
using Platform.Identity.Domain;
using Platform.Identity.Domain.Licences;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.People;
using Platform.Identity.Domain.Riders;
using Platform.Identity.Domain.Rules;
using Platform.Identity.Domain.WorkPhotos;
using Platform.Persistence;
using Platform.Settings;

namespace Platform.Identity.Infrastructure.Persistence;

public sealed class IdentityContext(DbContextOptions<IdentityContext> options)
    : ServiceContext(options, IdentityDomain.Assembly, typeof(IdentityContext).Assembly)
{
    internal DbSet<VehicleRule> VehicleRules => Set<VehicleRule>();

    internal DbSet<RiderProfile> RiderProfiles => Set<RiderProfile>();

    internal DbSet<Person> People => Set<Person>();

    internal DbSet<CompanyService> CompanyServices => Set<CompanyService>();

    internal DbSet<Vehicle> Vehicles => Set<Vehicle>();

    internal DbSet<Paper> Papers => Set<Paper>();

    internal DbSet<WorkPhoto> WorkPhotos => Set<WorkPhoto>();

    internal DbSet<PaperPicture> PaperPictures => Set<PaperPicture>();

    public Task LockAsync(Guid id, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync($"select pg_advisory_xact_lock(hashtextextended({id.ToString()}, 0))", cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasKnownSettings().HasKnownRights();
        base.OnModelCreating(modelBuilder);
    }
}
