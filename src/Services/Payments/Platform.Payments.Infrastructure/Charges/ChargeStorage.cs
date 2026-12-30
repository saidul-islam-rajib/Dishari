using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Platform.Payments.Application.Charges;
using Platform.Payments.Domain.Charges;
using Platform.Payments.Domain.Refunds;
using Platform.Payments.Infrastructure.Persistence;
using Platform.Payments.Infrastructure.Transfers;
using Platform.Persistence;

namespace Platform.Payments.Infrastructure.Charges;

internal sealed class ChargeStore(PaymentsContext context) : IChargeStore
{
    public Task<Charge?> FindAsync(string kind, Guid orderId, Guid payerId, CancellationToken cancellationToken) =>
        context.Charges.AsNoTracking().SingleOrDefaultAsync(
            charge => charge.Kind == kind && charge.OrderId == orderId && charge.PayerId == payerId, cancellationToken);

    public Task<Charge?> FindOpenAsync(string kind, Guid payerId, CancellationToken cancellationToken) =>
        context.Charges.AsNoTracking().OrderByDescending(charge => charge.MadeAt).FirstOrDefaultAsync(
            charge => charge.Kind == kind && charge.PayerId == payerId && charge.State == ChargeState.Open, cancellationToken);

    public async Task<IReadOnlyList<PaidCharge>> ListPaidAsync(
        string kind, Guid orderId, CancellationToken cancellationToken)
    {
        await context.Charges.Where(charge => charge.Kind == kind && charge.OrderId == orderId).LoadAsync(cancellationToken);
        Charge[] paid = [.. context.Charges.Local.Where(
            charge => charge.Kind == kind && charge.OrderId == orderId && charge.State == ChargeState.Paid)];
        Guid[] ids = [.. paid.Select(charge => charge.Id.Value)];
        await context.Refunds.Where(refund => refund.ChargeId != null && ids.Contains(refund.ChargeId.Value)).LoadAsync(cancellationToken);
        return [.. paid.Select(charge => new PaidCharge(
            charge,
            charge.Paisa - context.Refunds.Local.Where(refund => refund.TryId == charge.PaidBy && refund.State != RefundState.Stopped).Sum(refund => refund.Paisa)))];
    }

    public async Task<Charge?> TakeAsync(ChargeId id, CancellationToken cancellationToken)
    {
        var order = await context.Charges.Where(charge => charge.Id == id).Select(charge => charge.OrderId)
            .SingleOrDefaultAsync(cancellationToken);
        await context.LockAsync(order, cancellationToken);
        return await context.Charges.SingleOrDefaultAsync(charge => charge.Id == id, cancellationToken);
    }

    public async Task<Charge?> TakeAsync(string kind, Guid orderId, Guid payerId, CancellationToken cancellationToken) =>
        await FindAsync(kind, orderId, payerId, cancellationToken) is { } charge
            ? await TakeAsync(charge.Id, cancellationToken)
            : null;

    public Task<ChargeTry?> FindTryAsync(ChargeTryId id, CancellationToken cancellationToken) =>
        context.ChargeTries.SingleOrDefaultAsync(attempt => attempt.Id == id, cancellationToken);

    public Task<ChargeTry?> ReadTryAsync(ChargeTryId id, CancellationToken cancellationToken) =>
        context.ChargeTries.AsNoTracking().SingleOrDefaultAsync(attempt => attempt.Id == id, cancellationToken);

    public Task<ChargeTry?> FindReferenceAsync(string reference, CancellationToken cancellationToken) =>
        context.ChargeTries.AsNoTracking().SingleOrDefaultAsync(attempt => attempt.Reference == reference, cancellationToken);

    public async Task<IReadOnlyList<ChargeTry>> ListTriesAsync(ChargeId id, CancellationToken cancellationToken) =>
        await context.ChargeTries.AsNoTracking().Where(attempt => attempt.ChargeId == id)
            .OrderBy(attempt => attempt.MadeAt).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ChargeTryId>> ListDueAsync(
        DateTimeOffset now, int most, CancellationToken cancellationToken) =>
        await context.ChargeTries.Where(attempt => attempt.NextAt <= now)
            .OrderBy(attempt => attempt.NextAt).Select(attempt => attempt.Id).Take(most).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ChargeId>> ListEndedAsync(
        DateTimeOffset now, int most, CancellationToken cancellationToken) =>
        await context.Charges
            .Where(charge => charge.State == ChargeState.Open && charge.LastMoment <= now
                && !context.ChargeTries.Any(attempt => attempt.ChargeId == charge.Id && attempt.State == TryState.Waiting))
            .OrderBy(charge => charge.LastMoment).Select(charge => charge.Id).Take(most).ToListAsync(cancellationToken);

    public void Add(Charge charge) => context.Charges.Add(charge);

    public void Add(ChargeTry attempt) => context.ChargeTries.Add(attempt);
}

public sealed class ChargeWatch(
    IServiceScopeFactory scopes, AskingOptions options, TimeProvider clock, ILogger<ChargeWatch> logger)
    : RepeatedWork(scopes, options.LookEvery!.Value, clock, logger)
{
    protected override Task WorkAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<ChargeAsker>().RunAsync(cancellationToken);
}

internal sealed class ChargeMapping : IEntityTypeConfiguration<Charge>
{
    public void Configure(EntityTypeBuilder<Charge> builder)
    {
        builder.Property(charge => charge.State).HasConversion<string>();
        builder.HasIndex(charge => new { charge.Kind, charge.OrderId, charge.PayerId }).IsUnique();
        builder.HasIndex(charge => new { charge.State, charge.LastMoment });
        builder.HasIndex(charge => new { charge.PayerId, charge.MadeAt });
    }
}

internal sealed class ChargeTryMapping : IEntityTypeConfiguration<ChargeTry>
{
    public void Configure(EntityTypeBuilder<ChargeTry> builder)
    {
        builder.Property(attempt => attempt.State).HasConversion<string>();
        builder.Ignore(attempt => attempt.IsPaid);
        builder.HasOne<Charge>().WithMany().HasForeignKey(attempt => attempt.ChargeId);
        builder.HasIndex(attempt => attempt.NextAt);
        builder.HasIndex(attempt => attempt.CompanyNumber).IsUnique();
        builder.HasIndex(attempt => attempt.Reference).IsUnique();
    }
}
