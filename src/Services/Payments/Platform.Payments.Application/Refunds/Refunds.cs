using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Book;
using Platform.Payments.Application.Transfers;
using Platform.Payments.Contracts.Events;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Charges;
using Platform.Payments.Domain.Refunds;
using Platform.Payments.Domain.Transfers;

namespace Platform.Payments.Application.Refunds;

public sealed record RefundFilter(RefundState? State, Guid? PersonId, Guid? OrderId, Guid? After);

public interface IRefundStore
{
    Task<Refund?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task<long> SumToPlaceAsync(string kind, Guid orderId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Refund>> ListAsync(RefundFilter filter, int size, CancellationToken cancellationToken);

    void Add(Refund refund);
}

public sealed class RefundDesk(
    IRefundStore refunds,
    TransferDesk transfers,
    MoneyBook book,
    IEventPublisher publisher,
    IIdentifierSource identifiers,
    TimeProvider clock)
{
    public const string Subject = "refund";

    public static RefundRoute RouteOf(ChargeTry paid)
    {
        ArgumentNullException.ThrowIfNull(paid);
        return paid.ByHand ? RefundRoute.ByHand : RefundRoute.Company;
    }

    public Refund Make(RefundOf of, long paisa, RefundCause cause, Purpose from, RefundRoute route)
    {
        var refund = new Refund(new RefundId(identifiers.Next()), of, paisa, cause, from, route, clock.GetUtcNow());
        refunds.Add(refund);
        return refund;
    }

    public void PayBack(Charge charge, ChargeTry paid, long paisa, RefundCause cause, Purpose from)
    {
        ArgumentNullException.ThrowIfNull(charge);
        ArgumentNullException.ThrowIfNull(paid);
        var refund = Make(
            new RefundOf(charge.Kind, charge.OrderId, charge.PayerId, charge.Id.Value, paid.Id.Value),
            paisa,
            cause,
            from,
            RouteOf(paid));

        if (refund.Route == RefundRoute.Company)
        {
            transfers.PayBack(refund.Id.Value, paisa, paid.CompanyNumber!);
        }
    }

    public async Task StartAsync(Refund refund, ChargeTry? paid, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(refund);

        switch (refund.Route)
        {
            case RefundRoute.Company:
                transfers.PayBack(refund.Id.Value, refund.Paisa, paid!.CompanyNumber!);
                break;
            case RefundRoute.Place:
                await EndAsync(refund, isSent: false, cancellationToken);
                break;
            default:
                break;
        }
    }

    public async Task EndAsync(Refund refund, bool isSent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(refund);
        var now = clock.GetUtcNow();

        if (!refund.End(isSent, now))
        {
            return;
        }

        var to = isSent
            ? new Pot(refund.Route == RefundRoute.ByHand ? Purpose.Company : Purpose.OnTheWay)
            : new Pot(Purpose.OwedToPerson, refund.PersonId);
        await book.BookAsync(
            new Subject(Subject, refund.Id.Value),
            BookingKind.PaidBack,
            [new Movement(to, refund.Pot, refund.Paisa)],
            cancellationToken);
        await publisher.PublishAsync(
            new RefundFinished(refund.Kind, refund.OrderId, refund.PersonId, refund.Id.Value, refund.Paisa, !isSent, now),
            refund.OrderId.ToString());
    }
}

public sealed class RefundSent(IRefundStore refunds, RefundDesk desk) : IDomainEventHandler<TransferEnded>
{
    public async Task HandleAsync(TransferEnded domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        if (domainEvent.Kind == TransferKind.Refund
            && await refunds.FindAsync(domainEvent.SubjectId, cancellationToken) is { } refund)
        {
            await desk.EndAsync(refund, domainEvent.IsSent, cancellationToken);
        }
    }
}
