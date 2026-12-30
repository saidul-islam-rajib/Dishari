using Platform.Application;
using Platform.Payments.Application.Book;
using Platform.Payments.Application.Debts;
using Platform.Payments.Application.Earnings;
using Platform.Payments.Domain.Charges;

namespace Platform.Payments.Application.Charges;

public sealed class ChargePaidHandler(OrderDesk orders, DebtDesk debts, MoneyBook book) : IDomainEventHandler<ChargePaid>
{
    public async Task HandleAsync(ChargePaid domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        if (domainEvent.Kind == PayFeesOwedHandler.Kind)
        {
            await book.LockAsync(domainEvent.PayerId, cancellationToken);
            await debts.LookAsync(domainEvent.PayerId, cancellationToken);
            return;
        }

        await orders.HearPaidAsync(domainEvent.Kind, domainEvent.OrderId, cancellationToken);
    }
}
