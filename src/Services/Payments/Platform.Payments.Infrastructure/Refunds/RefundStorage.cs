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

    public void Add(Refund refund) => context.Refunds.Add(refund);
}

internal sealed class RefundMapping : IEntityTypeConfiguration<Refund>
{
    public void Configure(EntityTypeBuilder<Refund> builder)
    {
        builder.Property(refund => refund.Cause).HasConversion<string>();
        builder.Property(refund => refund.From).HasConversion<string>();
        builder.Property(refund => refund.State).HasConversion<string>();
        builder.HasIndex(refund => refund.ChargeId);
        builder.HasIndex(refund => new { refund.State, refund.MadeAt });
    }
}
