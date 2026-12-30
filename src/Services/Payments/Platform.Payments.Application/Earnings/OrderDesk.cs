using Platform.Domain;
using Platform.Orders.Contracts.Events;
using Platform.Payments.Application.Book;
using Platform.Payments.Application.Charges;
using Platform.Payments.Application.Debts;
using Platform.Payments.Application.Refunds;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Charges;
using Platform.Payments.Domain.Earnings;
using Platform.Payments.Domain.Refunds;

namespace Platform.Payments.Application.Earnings;

public interface IEarningStore
{
    Task<FinishedOrder?> TakeAsync(string kind, Guid orderId, CancellationToken cancellationToken);

    Task<IReadOnlyList<PayerFine>> ListFinesAsync(FinishedOrderId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> ListKnownFinesAsync(IReadOnlyCollection<Guid> fines, CancellationToken cancellationToken);

    Task<EarnerFine?> FindFineAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<EarnerFine>> ListOpenFinesAsync(Guid earnerId, CancellationToken cancellationToken);

    void Add(FinishedOrder order);

    void Add(PayerFine fine);

    void Add(EarnerFine fine);
}

public sealed class OrderDesk(
    IEarningStore orders,
    IChargeStore charges,
    MoneyBook book,
    RefundDesk refunds,
    DebtDesk debts,
    IIdentifierSource identifiers,
    TimeProvider clock)
{
    public async Task FinishAsync(OrderFinished finished, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(finished);

        if (await orders.TakeAsync(finished.Kind, finished.OrderId, cancellationToken) is not null)
        {
            return;
        }

        await book.LockAsync(finished.PayerId, cancellationToken);
        var known = await orders.ListKnownFinesAsync([.. finished.Fines.Select(fine => fine.FineId)], cancellationToken);
        var id = new FinishedOrderId(identifiers.Next());
        PayerFine[] fines = [.. finished.Fines.Where(fine => !known.Contains(fine.FineId)).Select(fine =>
            new PayerFine(new PayerFineId(fine.FineId), id, fine.Paisa, fine.GoesTo, fine.SharePaisa))];
        var (price, companyPart, fee, tip, fineCredit) = finished.Parts;
        var order = new FinishedOrder(
            id,
            finished.Kind,
            finished.OrderId,
            finished.EarnerId,
            finished.PayerId,
            finished.FinishedAt,
            finished.IsCash,
            new Parts(price, companyPart, fee, tip, fineCredit),
            fines.Sum(fine => fine.Paisa),
            finished.CampaignId,
            finished.WaitsForCheck);
        orders.Add(order);
        Array.ForEach(fines, orders.Add);
        var twice = finished.Fines.Where(fine => known.Contains(fine.FineId)).Sum(fine => fine.Paisa);

        if (finished.IsCash && twice > 0)
        {
            await book.BookAsync(
                new Subject("fine_twice", id.Value),
                BookingKind.Corrected,
                [new Movement(new Pot(Purpose.OwedToPerson, order.PayerId), new Pot(Purpose.OwedByPerson, order.EarnerId), twice)],
                cancellationToken);
        }

        await BookAsync(order, fines, cancellationToken);
    }

    public async Task DecideAsync(string kind, Guid orderId, bool isReal, CancellationToken cancellationToken)
    {
        if (await orders.TakeAsync(kind, orderId, cancellationToken) is not { } order)
        {
            throw new InvalidOperationException($"The order {orderId} was decided before it was finished.");
        }

        if (order.Decide(isReal))
        {
            await BookAsync(order, await orders.ListFinesAsync(order.Id, cancellationToken), cancellationToken);
        }
    }

    public async Task HearPaidAsync(string kind, Guid orderId, CancellationToken cancellationToken)
    {
        if (await orders.TakeAsync(kind, orderId, cancellationToken) is { } order)
        {
            await BookAsync(order, await orders.ListFinesAsync(order.Id, cancellationToken), cancellationToken);
        }
    }

    private async Task BookAsync(FinishedOrder order, IReadOnlyList<PayerFine> fines, CancellationToken cancellationToken)
    {
        if (order.Check == OrderCheck.Waiting)
        {
            return;
        }

        var paid = await charges.ListPaidAsync(order.Kind, order.OrderId, cancellationToken);
        var rest = paid.Sum(charge => charge.Left) - order.Due;

        if (rest < 0)
        {
            return;
        }

        await PayBackAsync(paid, rest, order.Check == OrderCheck.Refused ? RefundCause.NotReal : RefundCause.PaidTooMuch, cancellationToken);

        if (!order.MayBeBooked)
        {
            return;
        }

        var now = clock.GetUtcNow();
        order.Book(now);
        await book.LockAsync(order.EarnerId, cancellationToken);
        await book.BookAsync(
            new Subject(order.Kind, order.OrderId), BookingKind.Earned, order.MakeMovements(), cancellationToken);

        foreach (var fine in fines)
        {
            fine.Take(now);
            await book.BookAsync(
                new Subject(FineDesk.Subject, fine.Id.Value), BookingKind.FineTaken, fine.MakeMovements(order), cancellationToken);
        }

        await debts.LookAsync(order.EarnerId, cancellationToken);
    }

    private async Task PayBackAsync(
        IReadOnlyList<PaidCharge> paid, long rest, RefundCause cause, CancellationToken cancellationToken)
    {
        foreach (var (charge, left) in paid.OrderByDescending(charge => charge.Charge.EndedAt))
        {
            var back = Math.Min(rest, left);

            if (back > 0 && await charges.FindTryAsync(new ChargeTryId(charge.PaidBy!.Value), cancellationToken) is { } attempt)
            {
                refunds.PayBack(charge, attempt, back, cause, Purpose.Orders);
                rest -= back;
            }
        }
    }
}
