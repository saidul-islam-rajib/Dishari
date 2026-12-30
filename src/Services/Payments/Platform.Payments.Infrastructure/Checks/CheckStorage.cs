using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Platform.Payments.Application.Checks;
using Platform.Payments.Domain.Bank;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Charges;
using Platform.Payments.Domain.Checks;
using Platform.Payments.Domain.Transfers;
using Platform.Payments.Infrastructure.Persistence;
using Platform.Persistence;

namespace Platform.Payments.Infrastructure.Checks;

public sealed class CheckOptions
{
    public const string Section = "Checks";

    [Required]
    public TimeSpan? LookEvery { get; set; }
}

internal sealed class CheckStore(PaymentsContext context) : ICheckStore
{
    private static readonly Guid _one = new("0d9f0c53-7c42-4f0c-a5a3-51d3c9a1e204");

    public async Task<DateOnly?> FindLastDayAsync(CancellationToken cancellationToken) =>
        await context.CheckedDays.MaxAsync(day => (DateOnly?)day.Day, cancellationToken);

    public async Task<IReadOnlyList<CheckedDay>> ListDaysAsync(int most, CancellationToken cancellationToken) =>
        await context.CheckedDays.AsNoTracking().OrderByDescending(day => day.Day).Take(most).ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, long>> ReadBookedAsync(
        IReadOnlyCollection<Guid> numbers, CancellationToken cancellationToken)
    {
        TransferId[] ids = [.. numbers.Select(TransferId.From)];
        var subjects = await context.Transfers.Where(transfer => ids.Contains(transfer.Id))
            .Select(transfer => new { transfer.Id, transfer.SubjectId })
            .ToDictionaryAsync(transfer => transfer.SubjectId, transfer => transfer.Id.Value, cancellationToken);
        Guid[] all = [.. numbers.Except(subjects.Values).Concat(subjects.Keys)];
        var bookings = await context.Bookings.AsNoTracking()
            .Where(booking => all.Contains(booking.SubjectId)
                && (booking.Kind == BookingKind.Paid || booking.Kind == BookingKind.PaidOut || booking.Kind == BookingKind.PaidBack))
            .ToListAsync(cancellationToken);
        return bookings
            .SelectMany(booking => booking.Lines.Where(line => line.Purpose == Purpose.OnTheWay)
                .Select(line => (Number: subjects.GetValueOrDefault(booking.SubjectId, booking.SubjectId), line.Paisa)))
            .GroupBy(line => line.Number)
            .ToDictionary(lines => lines.Key, lines => lines.Sum(line => line.Paisa));
    }

    public async Task<IReadOnlyList<Guid>> ListNumbersAsync(
        DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        var comes = await context.ChargeTries
            .Where(attempt => attempt.State == TryState.Paid && !attempt.ByHand && attempt.EndedAt >= from && attempt.EndedAt < to)
            .Select(attempt => attempt.Id).ToListAsync(cancellationToken);
        var goes = await context.Transfers
            .Where(transfer => transfer.State == TransferState.Sent && transfer.EndedAt >= from && transfer.EndedAt < to)
            .Select(transfer => transfer.Id).ToListAsync(cancellationToken);
        return [.. comes.Select(id => id.Value), .. goes.Select(id => id.Value)];
    }

    public Task<bool> HasSettledAsync(string number, CancellationToken cancellationToken) =>
        context.BankLines.AnyAsync(line => line.Note == number && line.State == BankLineState.Used, cancellationToken);

    public async Task<IReadOnlySet<string>> ListKnownAsync(
        IReadOnlyCollection<string> references, CancellationToken cancellationToken) =>
        await context.Differences.Where(one => references.Contains(one.Reference)).Select(one => one.Reference)
            .ToHashSetAsync(cancellationToken);

    public async Task<IReadOnlyList<Difference>> ListOpenAsync(int most, CancellationToken cancellationToken)
    {
        await context.Differences.Where(one => one.ClosedAt == null)
            .OrderBy(one => one.Day).Take(most).LoadAsync(cancellationToken);
        return [.. context.Differences.Local.Where(one => one.ClosedAt is null).OrderBy(one => one.Day)];
    }

    public Task<Difference?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        context.Differences.SingleOrDefaultAsync(one => one.Id == new DifferenceId(id), cancellationToken);

    public async Task<MoneySituation> ReadSituationAsync(CancellationToken cancellationToken)
    {
        var sums = await context.BookingLines.GroupBy(line => line.Purpose)
            .Select(lines => new { Purpose = lines.Key, Paisa = lines.Sum(line => line.Paisa) })
            .ToDictionaryAsync(sum => sum.Purpose, sum => sum.Paisa, cancellationToken);
        return new MoneySituation(
            sums.GetValueOrDefault(Purpose.Company),
            sums.GetValueOrDefault(Purpose.OnTheWay),
            -sums.GetValueOrDefault(Purpose.OwedToPerson),
            -sums.GetValueOrDefault(Purpose.Payouts),
            sums.GetValueOrDefault(Purpose.OwedByPerson));
    }

    public async Task<MoneyStand> ReadStandAsync(CancellationToken cancellationToken)
    {
        if (await context.MoneyStands.SingleOrDefaultAsync(cancellationToken) is { } known)
        {
            return known;
        }

        var stand = new MoneyStand(_one);
        context.MoneyStands.Add(stand);
        return stand;
    }

    public Task LockAsync(CancellationToken cancellationToken) => context.LockAsync(_one, cancellationToken);

    public void Add(Difference difference) => context.Differences.Add(difference);

    public void Add(CheckedDay day) => context.CheckedDays.Add(day);
}

public sealed class CheckWatch(
    IServiceScopeFactory scopes, CheckOptions options, TimeProvider clock, ILogger<CheckWatch> logger)
    : RepeatedWork(scopes, options.LookEvery!.Value, clock, logger)
{
    protected override Task WorkAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<DailyCheck>().RunAsync(cancellationToken);
}

internal sealed class DifferenceMapping : IEntityTypeConfiguration<Difference>
{
    public void Configure(EntityTypeBuilder<Difference> builder)
    {
        builder.Property(one => one.Kind).HasConversion<string>();
        builder.HasIndex(one => one.Reference).IsUnique();
        builder.HasIndex(one => one.Day).HasFilter("closed_at is null");
    }
}

internal sealed class CheckedDayMapping : IEntityTypeConfiguration<CheckedDay>
{
    public void Configure(EntityTypeBuilder<CheckedDay> builder) => builder.HasKey(day => day.Day);
}

internal sealed class MoneyStandMapping : IEntityTypeConfiguration<MoneyStand>
{
    public void Configure(EntityTypeBuilder<MoneyStand> builder) =>
        builder.Property(stand => stand.Id).ValueGeneratedNever();
}
