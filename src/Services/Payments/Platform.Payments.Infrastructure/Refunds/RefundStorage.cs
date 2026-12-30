using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Payments.Application.Refunds;
using Platform.Payments.Domain.Refunds;
using Platform.Payments.Infrastructure.Persistence;

namespace Platform.Payments.Infrastructure.Refunds;

internal sealed class RefundStore(PaymentsContext context) : IRefundStore
{
    public Task<Refund?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        context.Refunds.SingleOrDefaultAsync(refund => refund.Id == new RefundId(id), cancellationToken);

    public Task<long> SumToPlaceAsync(string kind, Guid orderId, CancellationToken cancellationToken) =>
        context.Refunds
            .Where(refund => refund.Kind == kind
                && refund.OrderId == orderId
                && refund.Route == RefundRoute.Place
                && refund.State != RefundState.Stopped)
            .SumAsync(refund => refund.Paisa, cancellationToken);

    public async Task<IReadOnlyList<Refund>> ListAsync(RefundFilter filter, int size, CancellationToken cancellationToken)
    {
        var last = filter.After is { } after
            ? await context.Refunds.AsNoTracking().SingleOrDefaultAsync(
                refund => refund.Id == new RefundId(after), cancellationToken)
            : null;
        return await context.Refunds.AsNoTracking()
            .Where(refund => (filter.State == null || refund.State == filter.State)
                && (filter.PersonId == null || refund.PersonId == filter.PersonId)
                && (filter.OrderId == null || refund.OrderId == filter.OrderId)
                && (last == null || refund.MadeAt < last.MadeAt))
            .OrderByDescending(refund => refund.MadeAt).Take(size).ToListAsync(cancellationToken);
    }

    public void Add(Refund refund) => context.Refunds.Add(refund);
}

internal sealed class RefundMapping : IEntityTypeConfiguration<Refund>
{
    public void Configure(EntityTypeBuilder<Refund> builder)
    {
        builder.Property(refund => refund.Cause).HasConversion<string>();
        builder.Property(refund => refund.From).HasConversion<string>();
        builder.Property(refund => refund.Route).HasConversion<string>();
        builder.Property(refund => refund.State).HasConversion<string>();
        builder.Ignore(refund => refund.Pot);
        builder.HasIndex(refund => refund.ChargeId);
        builder.HasIndex(refund => refund.OrderId);
        builder.HasIndex(refund => new { refund.PersonId, refund.MadeAt });
        builder.HasIndex(refund => new { refund.State, refund.MadeAt });
    }
}
