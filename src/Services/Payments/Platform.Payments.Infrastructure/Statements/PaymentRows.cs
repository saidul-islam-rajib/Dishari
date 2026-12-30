using Microsoft.EntityFrameworkCore;
using Platform.Payments.Application.Statements;
using Platform.Payments.Domain.Charges;
using Platform.Payments.Domain.Earnings;
using Platform.Payments.Domain.Refunds;
using Platform.Payments.Infrastructure.Persistence;

namespace Platform.Payments.Infrastructure.Statements;

internal sealed class PaymentRows(PaymentsContext context) : IPaymentRows
{
    public async Task<IReadOnlyList<PaymentRow>> ListAsync(
        PaymentFilter filter, int size, CancellationToken cancellationToken)
    {
        var charges = await context.Charges
            .Where(charge => (filter.OrderId == null || charge.OrderId == filter.OrderId)
                && (filter.PersonId == null || charge.PayerId == filter.PersonId)
                && (filter.State == null || charge.State == filter.State)
                && charge.MadeAt < filter.Before)
            .OrderByDescending(charge => charge.MadeAt).Take(size)
            .Select(charge => new PaymentRow(
                charge.Kind,
                charge.OrderId,
                charge.PayerId,
                charge.Paisa,
                context.Refunds.Where(refund => refund.TryId != null && refund.TryId == charge.PaidBy && refund.State != RefundState.Stopped)
                    .Sum(refund => refund.Paisa),
                false,
                charge.Way,
                charge.State,
                charge.MadeAt))
            .ToListAsync(cancellationToken);
        var cash = filter.State is null or ChargeState.Paid
            ? await context.FinishedOrders
                .Where(order => order.IsCash
                    && order.Check != OrderCheck.Refused
                    && (filter.OrderId == null || order.OrderId == filter.OrderId)
                    && (filter.PersonId == null || order.PayerId == filter.PersonId)
                    && order.FinishedAt < filter.Before)
                .OrderByDescending(order => order.FinishedAt).Take(size)
                .Select(order => new PaymentRow(
                    order.Kind,
                    order.OrderId,
                    order.PayerId,
                    order.Parts.Price - order.Parts.CompanyPart - order.Parts.FineCredit + order.Parts.Tip + order.FinesPaisa,
                    context.Refunds
                        .Where(refund => refund.Kind == order.Kind
                            && refund.OrderId == order.OrderId
                            && refund.PersonId == order.PayerId
                            && refund.Route == RefundRoute.Place
                            && refund.State != RefundState.Stopped)
                        .Sum(refund => refund.Paisa),
                    true,
                    null,
                    ChargeState.Paid,
                    order.FinishedAt))
                .ToListAsync(cancellationToken)
            : [];
        return [.. charges.Concat(cash).OrderByDescending(row => row.At).Take(size)];
    }
}
