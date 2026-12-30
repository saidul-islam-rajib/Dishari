using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Platform.Payments.Application.Payouts;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Payouts;
using Platform.Payments.Infrastructure.Persistence;
using Platform.Persistence;

namespace Platform.Payments.Infrastructure.Payouts;

public sealed class PayoutOptions
{
    public const string Section = "Payouts";

    [Required]
    public TimeSpan? LookEvery { get; set; }
}

public sealed class PayoutDay
{
    public DateOnly Day { get; init; }

    public DateTimeOffset RunAt { get; init; }
}

internal sealed class PlaceStore(PaymentsContext context) : IPlaceStore
{
    public async Task<IReadOnlyList<PayoutPlace>> ListLivingAsync(Guid accountId, CancellationToken cancellationToken)
    {
        await context.PayoutPlaces.Where(place => place.AccountId == accountId && place.EndedAt == null)
            .LoadAsync(cancellationToken);
        return [.. context.PayoutPlaces.Local.Where(place => place.AccountId == accountId && place.EndedAt is null)];
    }

    public Task<PayoutPlace?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        context.PayoutPlaces.SingleOrDefaultAsync(place => place.Id == new PayoutPlaceId(id), cancellationToken);

    public async Task<PayoutPlace?> FindLastEndedAsync(Guid accountId, CancellationToken cancellationToken)
    {
        await context.PayoutPlaces.Where(place => place.AccountId == accountId && place.EndedAt != null)
            .OrderByDescending(place => place.EndedAt).Take(1).LoadAsync(cancellationToken);
        return context.PayoutPlaces.Local.Where(place => place.AccountId == accountId).MaxBy(place => place.EndedAt);
    }

    public async Task DropAllAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.PayoutPlaces.RemoveRange(
            await context.PayoutPlaces.Where(place => place.AccountId == accountId).ToListAsync(cancellationToken));

    public void Add(PayoutPlace place) => context.PayoutPlaces.Add(place);
}

internal sealed class PayoutStore(PaymentsContext context) : IPayoutStore
{
    public Task<Payout?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        context.Payouts.SingleOrDefaultAsync(payout => payout.Id == new PayoutId(id), cancellationToken);

    public Task<bool> HasLivingAsync(Guid accountId, CancellationToken cancellationToken) => context.Payouts.AnyAsync(
        payout => payout.AccountId == accountId
            && (payout.State == PayoutState.Approval || payout.State == PayoutState.Sending),
        cancellationToken);

    public async Task<IReadOnlyList<Payout>> ListAsync(PayoutFilter filter, int size, CancellationToken cancellationToken)
    {
        var last = filter.After is { } after
            ? await context.Payouts.AsNoTracking().SingleOrDefaultAsync(
                payout => payout.Id == new PayoutId(after), cancellationToken)
            : null;
        var found = await context.Payouts
            .Where(payout => (filter.AccountId == null || payout.AccountId == filter.AccountId)
                && (filter.State == null || payout.State == filter.State)
                && (last == null || payout.MadeAt < last.MadeAt))
            .OrderByDescending(payout => payout.MadeAt).Take(size).ToListAsync(cancellationToken);
        return [.. context.Payouts.Local
            .Where(payout => last is null
                && context.Entry(payout).State == EntityState.Added
                && (filter.AccountId is null || payout.AccountId == filter.AccountId))
            .Concat(found)];
    }

    public async Task<IReadOnlyList<Guid>> ListOwedAsync(CancellationToken cancellationToken) =>
        await context.BookingLines
            .Where(line => line.Purpose == Purpose.OwedToPerson || line.Purpose == Purpose.OwedByPerson)
            .GroupBy(line => line.Owner!.Value)
            .Where(lines => lines.Sum(line => line.Paisa) < 0)
            .Select(lines => lines.Key).ToListAsync(cancellationToken);

    public Task<bool> HasRunAsync(DateOnly day, CancellationToken cancellationToken) =>
        context.PayoutDays.AnyAsync(run => run.Day == day, cancellationToken);

    public async Task MarkPaidAsync(Guid accountId, Guid payoutId, CancellationToken cancellationToken)
    {
        await context.FinishedOrders
            .Where(order => order.EarnerId == accountId && order.PayoutId == null && order.BookedAt != null)
            .ExecuteUpdateAsync(order => order.SetProperty(change => change.PayoutId, payoutId), cancellationToken);
        await context.PayerFines
            .Where(fine => fine.GoesTo == accountId && fine.PayoutId == null && fine.TakenAt != null)
            .ExecuteUpdateAsync(fine => fine.SetProperty(change => change.PayoutId, payoutId), cancellationToken);
    }

    public async Task MarkUnpaidAsync(Guid payoutId, CancellationToken cancellationToken)
    {
        await context.FinishedOrders.Where(order => order.PayoutId == payoutId)
            .ExecuteUpdateAsync(order => order.SetProperty(change => change.PayoutId, (Guid?)null), cancellationToken);
        await context.PayerFines.Where(fine => fine.PayoutId == payoutId)
            .ExecuteUpdateAsync(fine => fine.SetProperty(change => change.PayoutId, (Guid?)null), cancellationToken);
    }

    public void Add(Payout payout) => context.Payouts.Add(payout);

    public void AddRun(DateOnly day, DateTimeOffset now) => context.PayoutDays.Add(new PayoutDay { Day = day, RunAt = now });
}

public sealed class PayoutWatch(
    IServiceScopeFactory scopes, PayoutOptions options, TimeProvider clock, ILogger<PayoutWatch> logger)
    : RepeatedWork(scopes, options.LookEvery!.Value, clock, logger)
{
    protected override Task WorkAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<PayoutRound>().RunAsync(cancellationToken);
}

internal sealed class PayoutPlaceMapping : IEntityTypeConfiguration<PayoutPlace>
{
    public void Configure(EntityTypeBuilder<PayoutPlace> builder)
    {
        builder.Property(place => place.Ending).HasConversion<string>();
        builder.HasIndex(place => new { place.AccountId, place.EndedAt });
    }
}

internal sealed class PayoutMapping : IEntityTypeConfiguration<Payout>
{
    public void Configure(EntityTypeBuilder<Payout> builder)
    {
        builder.Property(payout => payout.State).HasConversion<string>();
        builder.Ignore(payout => payout.IsLiving);
        builder.HasIndex(payout => payout.AccountId).IsUnique()
            .HasFilter($"state in ('{nameof(PayoutState.Approval)}', '{nameof(PayoutState.Sending)}')")
            .HasDatabaseName("one_living_payout");
        builder.HasIndex(payout => new { payout.AccountId, payout.MadeAt });
        builder.HasIndex(payout => new { payout.State, payout.MadeAt });
    }
}

internal sealed class PayoutDayMapping : IEntityTypeConfiguration<PayoutDay>
{
    public void Configure(EntityTypeBuilder<PayoutDay> builder) => builder.HasKey(run => run.Day);
}
