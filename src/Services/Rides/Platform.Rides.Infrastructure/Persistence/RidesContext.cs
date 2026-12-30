using Microsoft.EntityFrameworkCore;
using Platform.Access;
using Platform.Persistence;
using Platform.Rides.Domain;
using Platform.Rides.Domain.Areas;
using Platform.Rides.Domain.Fines;
using Platform.Rides.Domain.Offers;
using Platform.Rides.Domain.Prices;
using Platform.Rides.Domain.Ratings;
using Platform.Rides.Domain.Trips;
using Platform.Rides.Domain.Work;
using Platform.Settings;

namespace Platform.Rides.Infrastructure.Persistence;

public sealed class RidesContext(DbContextOptions<RidesContext> options)
    : ServiceContext(options, RidesDomain.Assembly, typeof(RidesContext).Assembly)
{
    internal DbSet<RideArea> RideAreas => Set<RideArea>();

    internal DbSet<KnownLicence> KnownLicences => Set<KnownLicence>();

    internal DbSet<PriceRule> PriceRules => Set<PriceRule>();

    internal DbSet<FixedPrice> FixedPrices => Set<FixedPrice>();

    internal DbSet<Quote> Quotes => Set<Quote>();

    internal DbSet<Rider> Riders => Set<Rider>();

    internal DbSet<RiskNotice> RiskNotices => Set<RiskNotice>();

    internal DbSet<Trip> Trips => Set<Trip>();

    internal DbSet<Customer> Customers => Set<Customer>();

    internal DbSet<CheckCase> CheckCases => Set<CheckCase>();

    internal DbSet<StreetCode> StreetCodes => Set<StreetCode>();

    internal DbSet<Offer> Offers => Set<Offer>();

    internal DbSet<Avoidance> Avoidances => Set<Avoidance>();

    internal DbSet<Fine> Fines => Set<Fine>();

    internal DbSet<FineCredit> FineCredits => Set<FineCredit>();

    internal DbSet<Rating> Ratings => Set<Rating>();

    internal DbSet<CancelRecord> CancelRecords => Set<CancelRecord>();

    internal DbSet<Pause> Pauses => Set<Pause>();

    public Task LockAsync(Guid id, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync($"select pg_advisory_xact_lock(hashtextextended({id.ToString()}, 0))", cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasKnownSettings().HasKnownRights();
        base.OnModelCreating(modelBuilder);
    }
}
