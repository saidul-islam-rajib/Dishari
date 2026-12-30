using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Platform.Persistence;
using Platform.Rides.Application.Offers;
using Platform.Rides.Domain.Offers;
using Platform.Rides.Domain.Trips;
using Platform.Rides.Domain.Work;
using Platform.Rides.Infrastructure.Persistence;

namespace Platform.Rides.Infrastructure.Offers;

public sealed class OfferOptions
{
    public const string Section = "Offers";

    [Required]
    public TimeSpan? LookEvery { get; set; }
}

public sealed class SearchWatch(IServiceScopeFactory scopes, OfferOptions options, TimeProvider clock, ILogger<SearchWatch> logger)
    : RepeatedWork(scopes, options.LookEvery!.Value, clock, logger)
{
    protected override Task WorkAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<RiderSearch>().LookAsync(cancellationToken);
}

public sealed class OfferStore(RidesContext context) : IOfferStore
{
    private const int MostAtOnce = 200;

    public async Task<IReadOnlyList<TripId>> ListDueAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        await context.Trips
            .Where(trip => (trip.State == TripState.Searching || (trip.State == TripState.Accepted && trip.RematchAt <= now))
                && !context.Offers.Any(offer => offer.TripId == trip.Id && offer.State == OfferState.Waiting && offer.EndsAt > now))
            .OrderBy(trip => trip.BookedAt)
            .Take(MostAtOnce)
            .Select(trip => trip.Id)
            .ToListAsync(cancellationToken);

    public Task<Offer?> FindAsync(OfferId id, CancellationToken cancellationToken) =>
        context.Offers.SingleOrDefaultAsync(offer => offer.Id == id, cancellationToken);

    public async Task<TripId?> FindTripAsync(OfferId id, Guid riderId, CancellationToken cancellationToken) =>
        (await context.Offers.AsNoTracking().SingleOrDefaultAsync(offer => offer.Id == id && offer.RiderId == riderId, cancellationToken))?.TripId;

    public Task<Offer?> FindWaitingAsync(TripId tripId, CancellationToken cancellationToken) =>
        context.Offers.SingleOrDefaultAsync(offer => offer.TripId == tripId && offer.State == OfferState.Waiting, cancellationToken);

    public Task<Offer?> FindForRiderAsync(Guid riderId, CancellationToken cancellationToken) =>
        context.Offers.AsNoTracking().SingleOrDefaultAsync(offer => offer.RiderId == riderId && offer.State == OfferState.Waiting, cancellationToken);

    public async Task<IReadOnlyList<Offer>> ListAsync(TripId tripId, CancellationToken cancellationToken) =>
        await context.Offers.AsNoTracking().Where(offer => offer.TripId == tripId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Rider>> ListFreeAsync(IReadOnlyCollection<Guid> accounts, CancellationToken cancellationToken)
    {
        var ids = accounts.Select(account => new RiderId(account)).ToArray();
        var busy = await context.Trips
            .Where(trip => accounts.Contains(trip.RiderId!.Value) && Trip.OpenStates.Contains(trip.State))
            .Select(trip => trip.RiderId!.Value)
            .Concat(context.Offers
                .Where(offer => accounts.Contains(offer.RiderId) && offer.State == OfferState.Waiting)
                .Select(offer => offer.RiderId))
            .ToListAsync(cancellationToken);
        return
        [
            .. (await context.Riders.AsNoTracking().Where(rider => ids.Contains(rider.Id) && rider.IsOnline).ToListAsync(cancellationToken))
                .Where(rider => !busy.Contains(rider.Id.Value)),
        ];
    }

    public async Task<IReadOnlyList<Guid>> ListAvoidedAsync(Guid accountId, CancellationToken cancellationToken) =>
        await context.Avoidances
            .Where(one => one.AccountId == accountId || one.OtherId == accountId)
            .Select(one => one.AccountId == accountId ? one.OtherId : one.AccountId)
            .ToListAsync(cancellationToken);

    public Task<Avoidance?> FindAvoidanceAsync(Guid accountId, Guid otherId, CancellationToken cancellationToken) =>
        context.Avoidances.SingleOrDefaultAsync(one => one.AccountId == accountId && one.OtherId == otherId, cancellationToken);

    public void Add(Offer offer) => context.Offers.Add(offer);

    public void Add(Avoidance avoidance) => context.Avoidances.Add(avoidance);

    public void Remove(Avoidance avoidance) => context.Avoidances.Remove(avoidance);

    public async Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        await context.Avoidances.Where(one => one.AccountId == accountId || one.OtherId == accountId).ExecuteDeleteAsync(cancellationToken);
        await context.Offers
            .Where(offer => offer.State == OfferState.Waiting
                && context.Trips.Any(trip => trip.Id == offer.TripId && trip.CustomerId == accountId))
            .ExecuteUpdateAsync(change => change.SetProperty(offer => offer.State, OfferState.Withdrawn), cancellationToken);
        await context.Offers.Where(offer => offer.RiderId == accountId).ExecuteDeleteAsync(cancellationToken);
    }
}

internal sealed class OfferMapping : IEntityTypeConfiguration<Offer>
{
    private const string OnlyWaiting = "state = 'Waiting'";

    public void Configure(EntityTypeBuilder<Offer> builder)
    {
        builder.Property(offer => offer.State).HasConversion<string>();
        builder.HasIndex(offer => offer.RiderId, "waiting_of_rider").IsUnique().HasFilter(OnlyWaiting);
        builder.HasIndex(offer => offer.TripId, "waiting_of_trip").IsUnique().HasFilter(OnlyWaiting);
        builder.HasIndex(offer => offer.TripId);
        builder.HasOne<Trip>().WithMany().HasForeignKey(offer => offer.TripId);
    }
}

internal sealed class AvoidanceMapping : IEntityTypeConfiguration<Avoidance>
{
    public void Configure(EntityTypeBuilder<Avoidance> builder)
    {
        builder.HasIndex(one => new { one.AccountId, one.OtherId }).IsUnique();
        builder.HasIndex(one => one.OtherId);
    }
}
