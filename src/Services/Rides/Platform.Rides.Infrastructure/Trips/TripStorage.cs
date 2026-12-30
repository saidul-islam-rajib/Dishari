using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Application;
using Platform.Identity.Contracts.Events;
using Platform.Persistence;
using Platform.Rides.Application;
using Platform.Rides.Application.Trips;
using Platform.Rides.Domain.Trips;
using Platform.Rides.Infrastructure.Persistence;

namespace Platform.Rides.Infrastructure.Trips;

public sealed class PersonConsumer(CustomerNews news) : IEventConsumer<PersonChecked>
{
    public Task HandleAsync(PersonChecked integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var (account, isChecked, isWoman, version) = integrationEvent;
        return news.LearnAsync(account, isChecked, isWoman, version, cancellationToken);
    }
}

public sealed class TripStore(RidesContext context, TimeProvider clock) : ITripStore
{
    public Task LockAsync(Guid id, CancellationToken cancellationToken) => context.LockAsync(id, cancellationToken);

    public Task<Trip?> FindAsync(TripId id, CancellationToken cancellationToken) =>
        context.Trips.SingleOrDefaultAsync(trip => trip.Id == id, cancellationToken);

    public Task<bool> IsQuoteUsedAsync(Guid quoteId, CancellationToken cancellationToken) =>
        context.Trips.AnyAsync(trip => trip.QuoteId == quoteId, cancellationToken);

    public async Task<IReadOnlyList<Trip>> ListOpenAsync(Guid customerId, CancellationToken cancellationToken) =>
        await context.Trips.AsNoTracking()
            .Where(trip => trip.CustomerId == customerId && Trip.OpenStates.Contains(trip.State))
            .OrderBy(trip => trip.BookedAt)
            .ToListAsync(cancellationToken);

    public Task<Trip?> FindOfRiderAsync(Guid riderId, CancellationToken cancellationToken) =>
        context.Trips.AsNoTracking()
            .Where(trip => trip.RiderId == riderId
                && (Trip.OpenStates.Contains(trip.State)
                    || (trip.State == TripState.Finished && trip.PayWay == PayWay.Cash && trip.RiderGotCashAt == null)))
            .OrderByDescending(trip => trip.AcceptedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Trip>> ListUnsettledAsync(DateTimeOffset gotBefore, CancellationToken cancellationToken) =>
        await context.Trips
            .Where(trip => trip.State == TripState.Finished && trip.RiderGotCashAt < gotBefore)
            .ToListAsync(cancellationToken);

    public Task<Customer?> FindCustomerAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var id = new CustomerId(accountId);
        return context.Customers.SingleOrDefaultAsync(customer => customer.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<CheckCase>> ListCasesAsync(CancellationToken cancellationToken) =>
        await context.CheckCases.AsNoTracking().OrderBy(check => check.Id).ToListAsync(cancellationToken);

    public Task<CheckCase?> FindCaseAsync(CheckCaseId id, CancellationToken cancellationToken) =>
        context.CheckCases.SingleOrDefaultAsync(check => check.Id == id, cancellationToken);

    public void Add(Trip trip) => context.Trips.Add(trip);

    public void Add(Customer customer) => context.Customers.Add(customer);

    public void Add(CheckCase check) => context.CheckCases.Add(check);

    public void Remove(CheckCase check) => context.CheckCases.Remove(check);

    public async Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        foreach (var trip in await context.Trips.Where(trip => trip.CustomerId == accountId).ToListAsync(cancellationToken))
        {
            trip.ForgetCustomer(clock.GetUtcNow());
        }

        foreach (var trip in await context.Trips.Where(trip => trip.RiderId == accountId).ToListAsync(cancellationToken))
        {
            trip.ForgetRider(accountId);
        }

        var id = new CustomerId(accountId);
        await context.Customers.Where(customer => customer.Id == id).ExecuteDeleteAsync(cancellationToken);
    }
}

internal sealed class TripSettler(ITripStore trips, RidesContext context, ISettings settings, TimeProvider clock) : ICleaner
{
    public async Task CleanAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var hours = (await settings.ReadAsync(cancellationToken)).WholeNumber(RideSettings.SettleHours);

        foreach (var trip in await trips.ListUnsettledAsync(now.AddHours(-hours), cancellationToken))
        {
            trip.Settle(now);
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}

internal sealed class TripMapping : IEntityTypeConfiguration<Trip>
{
    public void Configure(EntityTypeBuilder<Trip> builder)
    {
        builder.Property(trip => trip.State).HasConversion<string>();
        builder.Property(trip => trip.PayWay).HasConversion<string>();
        builder.Property(trip => trip.Plan).HasJson();
        builder.Property(trip => trip.Wishes).HasJson();
        builder.Property(trip => trip.Traveller!).HasJson().IsRequired(false);
        builder.Property(trip => trip.Steps).HasJson();
        builder.Property(trip => trip.Change!).HasJson().IsRequired(false);
        builder.Property(trip => trip.Approach!).HasJson().IsRequired(false);
        builder.Property(trip => trip.Extras).HasJson();
        builder.Property(trip => trip.CancelAnswers).HasJson();
        builder.Property(trip => trip.Cancels).HasJson();
        builder.Property(trip => trip.Ending!).HasJson().IsRequired(false);
        builder.HasIndex(trip => trip.RiderGotCashAt, "unsettled").HasFilter("state = 'Finished'");
        builder.HasIndex(trip => trip.RematchAt, "late").HasFilter("state = 'Accepted'");
        builder.HasIndex(trip => new { trip.RiderId, trip.AcceptedAt });
        builder.Property(trip => trip.Hints).HasJson();
        builder.HasIndex(trip => trip.RiderId, "open_of_rider").IsUnique()
            .HasFilter("rider_id is not null and state in ('Accepted', 'Arrived', 'Riding')");
        builder.HasIndex(trip => trip.BookedAt, "searching").HasFilter("state = 'Searching'");
        builder.HasIndex(trip => trip.QuoteId).IsUnique();
        builder.HasIndex(trip => new { trip.CustomerId, trip.BookedAt });
        builder.Ignore(trip => trip.IsOpen);
        builder.Property(trip => trip.Version).IsConcurrencyToken();
    }
}

internal sealed class CustomerMapping : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder) =>
        builder.Property(customer => customer.Version).IsConcurrencyToken();
}

internal sealed class CheckCaseMapping : IEntityTypeConfiguration<CheckCase>
{
    public void Configure(EntityTypeBuilder<CheckCase> builder)
    {
        builder.Property(check => check.Rule).HasJson();
        builder.Property(check => check.Version).IsConcurrencyToken();
    }
}
