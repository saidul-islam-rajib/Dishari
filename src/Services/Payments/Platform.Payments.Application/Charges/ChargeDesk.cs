using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Book;
using Platform.Payments.Application.Refunds;
using Platform.Payments.Application.Transfers;
using Platform.Payments.Application.Ways;
using Platform.Payments.Contracts.Events;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Charges;
using Platform.Payments.Domain.Refunds;

namespace Platform.Payments.Application.Charges;

public sealed record PaidCharge(Charge Charge, long Left);

public interface IChargeStore
{
    Task<Charge?> FindOpenAsync(string kind, Guid payerId, CancellationToken cancellationToken);

    Task<IReadOnlyList<PaidCharge>> ListPaidAsync(string kind, Guid orderId, CancellationToken cancellationToken);

    Task<Charge?> FindAsync(string kind, Guid orderId, Guid payerId, CancellationToken cancellationToken);

    Task<Charge?> TakeAsync(ChargeId id, CancellationToken cancellationToken);

    Task<Charge?> TakeAsync(string kind, Guid orderId, Guid payerId, CancellationToken cancellationToken);

    Task<ChargeTry?> FindTryAsync(ChargeTryId id, CancellationToken cancellationToken);

    Task<ChargeTry?> ReadTryAsync(ChargeTryId id, CancellationToken cancellationToken);

    Task<ChargeTry?> FindReferenceAsync(string reference, CancellationToken cancellationToken);

    Task<IReadOnlyList<ChargeTry>> ListTriesAsync(ChargeId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<ChargeTryId>> ListDueAsync(DateTimeOffset now, int most, CancellationToken cancellationToken);

    Task<IReadOnlyList<ChargeId>> ListEndedAsync(DateTimeOffset now, int most, CancellationToken cancellationToken);

    void Add(Charge charge);

    void Add(ChargeTry attempt);
}

public sealed class ChargeDesk(
    IChargeStore charges,
    IPayWays ways,
    MoneyBook book,
    RefundDesk refunds,
    IEventPublisher publisher,
    IIdentifierSource identifiers,
    TimeProvider clock)
{
    public const string Subject = "charge";

    public Purpose PurposeOf(Charge charge)
    {
        ArgumentNullException.ThrowIfNull(charge);
        return ways.Orders.Single(order => order.Key == charge.Kind).Books switch
        {
            OrderBook.Sales => Purpose.Sales,
            OrderBook.Debt => Purpose.OwedByPerson,
            _ => Purpose.Orders,
        };
    }

    public async Task ArriveAsync(
        Charge charge, ChargeTry attempt, long paisa, string companyNumber, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(charge);
        ArgumentNullException.ThrowIfNull(attempt);
        var now = clock.GetUtcNow();
        var before = charge.State;

        if (!attempt.Arrive(paisa, companyNumber, now))
        {
            return;
        }

        var isSettled = charge.Settle(attempt, now);
        var purpose = isSettled ? PurposeOf(charge) : Purpose.Orders;
        await book.BookAsync(
            new Subject(Subject, attempt.Id.Value),
            BookingKind.Paid,
            [new Movement(PotOf(purpose, charge), PlaceOf(attempt), paisa)],
            cancellationToken);

        if (isSettled)
        {
            await publisher.PublishAsync(
                new ChargeSettled(charge.Kind, charge.OrderId, charge.PayerId, paisa, attempt.Way, now), charge.OrderId.ToString());
            return;
        }

        refunds.PayBack(charge, attempt, paisa, CauseOf(before), purpose);
    }

    public ChargeTry Reuse(ChargeTry attempt)
    {
        ArgumentNullException.ThrowIfNull(attempt);

        if (!attempt.IsPaid)
        {
            return attempt;
        }

        var another = new ChargeTry(
            new ChargeTryId(identifiers.Next()), attempt.ChargeId, attempt.Way, reference: null, clock.GetUtcNow(), until: null);
        charges.Add(another);
        return another;
    }

    public async Task ExpireAsync(ChargeId id, CancellationToken cancellationToken)
    {
        if (await charges.TakeAsync(id, cancellationToken) is not { } charge
            || (await charges.ListTriesAsync(id, cancellationToken)).Any(attempt => attempt.State == TryState.Waiting)
            || !charge.Expire(clock.GetUtcNow()))
        {
            return;
        }

        await publisher.PublishAsync(
            new ChargeRefused(charge.Kind, charge.OrderId, charge.PayerId, clock.GetUtcNow()), charge.OrderId.ToString());
    }

    public async Task WithdrawAsync(string kind, Guid orderId, Guid payerId, CancellationToken cancellationToken)
    {
        if (await charges.TakeAsync(kind, orderId, payerId, cancellationToken) is not { } charge)
        {
            return;
        }

        var left = (await charges.ListPaidAsync(kind, orderId, cancellationToken))
            .SingleOrDefault(paid => paid.Charge.Id == charge.Id)?.Left ?? 0;

        if (charge.Withdraw(clock.GetUtcNow())
            && left > 0
            && charge.PaidBy is { } id
            && await charges.FindTryAsync(new ChargeTryId(id), cancellationToken) is { } paid)
        {
            refunds.PayBack(charge, paid, left, RefundCause.Withdrawn, PurposeOf(charge));
        }
    }

    private static Pot PotOf(Purpose purpose, Charge charge) =>
        new(purpose, purpose == Purpose.OwedByPerson ? charge.PayerId : null);

    private static Pot PlaceOf(ChargeTry attempt) => new(attempt.ByHand ? Purpose.Company : Purpose.OnTheWay);

    private static RefundCause CauseOf(ChargeState state) => state switch
    {
        ChargeState.Open => RefundCause.WrongAmount,
        ChargeState.Paid => RefundCause.PaidTwice,
        ChargeState.Expired => RefundCause.PaidLate,
        _ => RefundCause.Withdrawn,
    };
}
