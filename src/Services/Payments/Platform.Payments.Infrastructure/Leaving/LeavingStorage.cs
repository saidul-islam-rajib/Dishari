using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Platform.Application;
using Platform.Payments.Application;
using Platform.Payments.Application.Leaving;
using Platform.Payments.Domain.Earnings;
using Platform.Payments.Domain.Leaving;
using Platform.Payments.Infrastructure.Persistence;
using Platform.Persistence;

namespace Platform.Payments.Infrastructure.Leaving;

public sealed class LeavingOptions
{
    public const string Section = "Leaving";

    [Required]
    public TimeSpan? LookEvery { get; set; }
}

internal sealed class LeavingStore(PaymentsContext context) : ILeavingStore
{
    public Task<ClosedAccount?> FindAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.ClosedAccounts.SingleOrDefaultAsync(account => account.Id == new ClosedAccountId(accountId), cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListOpenAsync(CancellationToken cancellationToken) =>
        [.. (await context.ClosedAccounts.Where(account => account.EndedAt == null)
            .OrderBy(account => account.ClosedAt).Select(account => account.Id).ToListAsync(cancellationToken))
            .Select(id => id.Value)];

    public Task<bool> HasMoneyComingAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.FinishedOrders.AnyAsync(
            order => order.EarnerId == accountId && order.BookedAt == null && order.Check != OrderCheck.Refused, cancellationToken);

    public void Add(ClosedAccount account) => context.ClosedAccounts.Add(account);
}

public sealed class LeavingWatch(
    IServiceScopeFactory scopes, LeavingOptions options, TimeProvider clock, ILogger<LeavingWatch> logger)
    : RepeatedWork(scopes, options.LookEvery!.Value, clock, logger)
{
    protected override Task WorkAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<LeavingRound>().RunAsync(cancellationToken);
}

internal sealed class MoneyCleaner(PaymentsContext context, ISettings settings, TimeProvider clock) : ICleaner
{
    public async Task CleanAsync(CancellationToken cancellationToken)
    {
        var years = (await settings.ReadAsync(cancellationToken)).WholeNumber(PaymentsSettings.KeepYears);
        var old = clock.GetUtcNow().AddYears(-years);
        await context.BankLines.Where(line => line.AddedAt < old && line.Text != string.Empty)
            .ExecuteUpdateAsync(line => line.SetProperty(change => change.Text, string.Empty), cancellationToken);
        await context.Payouts.Where(payout => payout.EndedAt < old && payout.LastDigits != null)
            .ExecuteUpdateAsync(payout => payout.SetProperty(change => change.LastDigits, (string?)null), cancellationToken);
        await context.Refunds.Where(refund => refund.EndedAt < old && refund.Reason != null)
            .ExecuteUpdateAsync(refund => refund.SetProperty(change => change.Reason, (string?)null), cancellationToken);
        await context.PayoutPlaces.Where(place => place.EndedAt < old).ExecuteDeleteAsync(cancellationToken);
        await context.ClosedAccounts.Where(account => account.EndedAt < old).ExecuteDeleteAsync(cancellationToken);
    }
}

internal sealed class ClosedAccountMapping : IEntityTypeConfiguration<ClosedAccount>
{
    public void Configure(EntityTypeBuilder<ClosedAccount> builder) =>
        builder.HasIndex(account => account.ClosedAt).HasFilter("ended_at is null");
}
