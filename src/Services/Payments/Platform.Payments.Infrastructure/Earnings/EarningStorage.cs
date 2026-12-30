using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Payments.Application.Earnings;
using Platform.Payments.Domain.Earnings;
using Platform.Payments.Infrastructure.Persistence;

namespace Platform.Payments.Infrastructure.Earnings;

internal sealed class EarningStore(PaymentsContext context) : IEarningStore
{
    public async Task<FinishedOrder?> TakeAsync(string kind, Guid orderId, CancellationToken cancellationToken)
    {
        await context.LockAsync(orderId, cancellationToken);
        return await context.FinishedOrders.SingleOrDefaultAsync(
            order => order.Kind == kind && order.OrderId == orderId, cancellationToken);
    }

    public async Task<IReadOnlyList<PayerFine>> ListFinesAsync(FinishedOrderId id, CancellationToken cancellationToken) =>
        await context.PayerFines.Where(fine => fine.OrderId == id).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListKnownFinesAsync(
        IReadOnlyCollection<Guid> fines, CancellationToken cancellationToken)
    {
        PayerFineId[] ids = [.. fines.Select(PayerFineId.From)];
        return [.. (await context.PayerFines.Where(fine => ids.Contains(fine.Id)).Select(fine => fine.Id)
            .ToListAsync(cancellationToken)).Select(id => id.Value)];
    }

    public Task<EarnerFine?> FindFineAsync(Guid id, CancellationToken cancellationToken) =>
        context.EarnerFines.SingleOrDefaultAsync(fine => fine.Id == new EarnerFineId(id), cancellationToken);

    public async Task<IReadOnlyList<EarnerFine>> ListOpenFinesAsync(Guid earnerId, CancellationToken cancellationToken) =>
        await context.EarnerFines.Where(fine => fine.EarnerId == earnerId && fine.State == EarnerFineState.Open)
            .OrderBy(fine => fine.GivenAt).ToListAsync(cancellationToken);

    public void Add(FinishedOrder order) => context.FinishedOrders.Add(order);

    public void Add(PayerFine fine) => context.PayerFines.Add(fine);

    public void Add(EarnerFine fine) => context.EarnerFines.Add(fine);
}

internal sealed class FinishedOrderMapping : IEntityTypeConfiguration<FinishedOrder>
{
    public void Configure(EntityTypeBuilder<FinishedOrder> builder)
    {
        builder.Property(order => order.Check).HasConversion<string>();
        builder.Ignore(order => order.Due).Ignore(order => order.MayBeBooked);
        builder.ComplexProperty(order => order.Parts, parts =>
        {
            parts.Property(part => part.Price).HasColumnName("price");
            parts.Property(part => part.CompanyPart).HasColumnName("company_part");
            parts.Property(part => part.Fee).HasColumnName("fee");
            parts.Property(part => part.Tip).HasColumnName("tip");
            parts.Property(part => part.FineCredit).HasColumnName("fine_credit");
            parts.Ignore(part => part.OfPayer).Ignore(part => part.OfEarner).Ignore(part => part.AreRight);
        });
        builder.HasIndex(order => new { order.Kind, order.OrderId }).IsUnique();
        builder.HasIndex(order => new { order.EarnerId, order.FinishedAt });
        builder.HasIndex(order => new { order.PayerId, order.FinishedAt });
        builder.HasIndex(order => order.PayoutId);
    }
}

internal sealed class PayerFineMapping : IEntityTypeConfiguration<PayerFine>
{
    public void Configure(EntityTypeBuilder<PayerFine> builder)
    {
        builder.HasOne<FinishedOrder>().WithMany().HasForeignKey(fine => fine.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(fine => new { fine.GoesTo, fine.TakenAt });
        builder.HasIndex(fine => fine.PayoutId);
    }
}

internal sealed class EarnerFineMapping : IEntityTypeConfiguration<EarnerFine>
{
    public void Configure(EntityTypeBuilder<EarnerFine> builder)
    {
        builder.Property(fine => fine.State).HasConversion<string>();
        builder.HasIndex(fine => new { fine.EarnerId, fine.State, fine.GivenAt });
    }
}
