using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Book;
using Platform.Payments.Application.Transfers;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Charges;
using Platform.Payments.Domain.Refunds;
using Platform.Payments.Domain.Transfers;

namespace Platform.Payments.Application.Refunds;

public interface IRefundStore
{
    Task<Refund?> FindAsync(Guid id, CancellationToken cancellationToken);

    void Add(Refund refund);
}

public sealed class RefundDesk(IRefundStore refunds, TransferDesk transfers, IIdentifierSource identifiers, TimeProvider clock)
{
    public void PayBack(Charge charge, ChargeTry paid, long paisa, RefundCause cause, Purpose from)
    {
        ArgumentNullException.ThrowIfNull(charge);
        ArgumentNullException.ThrowIfNull(paid);
        var refund = new Refund(
            new RefundId(identifiers.Next()),
            charge.Id.Value,
            paid.Id.Value,
            charge.PayerId,
            paisa,
            cause,
            from,
            paid.ByHand,
            clock.GetUtcNow());
        refunds.Add(refund);

        if (!paid.ByHand)
        {
            transfers.PayBack(refund.Id.Value, paisa, paid.CompanyNumber!);
        }
    }
}

public sealed class RefundSent(IRefundStore refunds, MoneyBook book) : IDomainEventHandler<TransferEnded>
{
    public const string Subject = "refund";

    public async Task HandleAsync(TransferEnded domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        if (domainEvent.Kind != TransferKind.Refund
            || await refunds.FindAsync(domainEvent.SubjectId, cancellationToken) is not { } refund
            || !refund.End(domainEvent.IsSent, domainEvent.OccurredAt)
            || !domainEvent.IsSent)
        {
            return;
        }

        var from = new Pot(refund.From, refund.From == Purpose.OwedByPerson ? refund.PersonId : null);
        await book.BookAsync(
            new Subject(Subject, refund.Id.Value),
            BookingKind.PaidBack,
            [new Movement(new Pot(Purpose.OnTheWay), from, refund.Paisa)],
            cancellationToken);
    }
}
