using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Book;
using Platform.Payments.Application.Company;
using Platform.Payments.Application.Debts;
using Platform.Payments.Application.Earnings;
using Platform.Payments.Application.Transfers;
using Platform.Payments.Contracts.Events;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Payouts;
using Platform.Payments.Domain.Transfers;

namespace Platform.Payments.Application.Payouts;

public sealed record PayoutFilter(Guid? AccountId, PayoutState? State, Guid? After);

public interface IPayoutStore
{
    Task<Payout?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> HasLivingAsync(Guid accountId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Payout>> ListAsync(PayoutFilter filter, int size, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> ListOwedAsync(CancellationToken cancellationToken);

    Task<bool> HasRunAsync(DateOnly day, CancellationToken cancellationToken);

    Task MarkPaidAsync(Guid accountId, Guid payoutId, CancellationToken cancellationToken);

    Task MarkUnpaidAsync(Guid payoutId, CancellationToken cancellationToken);

    void Add(Payout payout);

    void AddRun(DateOnly day, DateTimeOffset now);
}

public sealed class PayoutDesk(
    IPayoutStore payouts,
    PlaceDesk places,
    CompanyDesk company,
    MoneyBook book,
    FineDesk fines,
    DebtDesk debts,
    TransferDesk transfers,
    ISettings settings,
    IEventPublisher publisher,
    IIdentifierSource identifiers,
    TimeProvider clock)
{
    public const string Subject = "payout";
    private const string Settlement = "settlement";

    public async Task<Result<Payout>> PayAsync(Guid person, PayoutOccasion occasion, CancellationToken cancellationToken)
    {
        await book.LockAsync(person, cancellationToken);
        await SettleAsync(person, cancellationToken);
        await fines.TakeAsync(person, cancellationToken);
        await debts.LookAsync(person, cancellationToken);
        var known = await settings.ReadAsync(cancellationToken);
        var paisa = await book.OwedToAsync(person, cancellationToken);

        var least = occasion == PayoutOccasion.Leaving ? 1 : Money.FromTaka(known.WholeNumber(PaymentsSettings.PayoutLeast));

        if (paisa <= 0 || paisa < least)
        {
            return new Error(PayoutErrorCodes.TooLittle, ErrorKind.Conflict);
        }

        if (!await company.IsReadyAsync(cancellationToken))
        {
            return new Error(PayoutErrorCodes.Closed, ErrorKind.Unavailable);
        }

        if (await payouts.HasLivingAsync(person, cancellationToken))
        {
            return new Error(PayoutErrorCodes.OneOnItsWay, ErrorKind.Conflict);
        }

        if (await places.TakeInUseAsync(person, cancellationToken) is not { } place)
        {
            return await places.HasWaitingAsync(person, cancellationToken)
                ? new Error(PayoutErrorCodes.PlaceWaits, ErrorKind.Conflict)
                : new Error(PayoutErrorCodes.NoPlace, ErrorKind.Conflict);
        }

        var needsApproval = paisa >= Money.FromTaka(known.WholeNumber(PaymentsSettings.SecondPersonTaka));
        var payout = new Payout(new PayoutId(identifiers.Next()), person, paisa, occasion == PayoutOccasion.Asked, needsApproval, clock.GetUtcNow());
        payouts.Add(payout);
        await payouts.MarkPaidAsync(person, payout.Id.Value, cancellationToken);
        await book.BookAsync(
            new Subject(Subject, payout.Id.Value),
            BookingKind.Promised,
            [new Movement(new Pot(Purpose.Payouts), new Pot(Purpose.OwedToPerson, person), paisa)],
            cancellationToken);

        if (needsApproval)
        {
            payout.SendTo(place);
        }
        else
        {
            Send(payout, place);
        }

        return payout;
    }

    public async Task<Result> ApproveAsync(Payout payout, Guid member, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payout);

        if (!await company.IsReadyAsync(cancellationToken))
        {
            return new Error(PayoutErrorCodes.Closed, ErrorKind.Unavailable);
        }

        if (await places.TakeInUseAsync(payout.AccountId, cancellationToken) is not { } place)
        {
            return new Error(PayoutErrorCodes.NoPlace, ErrorKind.Conflict);
        }

        var approved = payout.Approve(member, clock.GetUtcNow());

        if (approved.Succeeded)
        {
            Send(payout, place);
        }

        return approved;
    }

    public async Task<Result> StopAsync(Payout payout, Guid member, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payout);
        var stopped = payout.Stop(member, clock.GetUtcNow());

        if (stopped.Succeeded)
        {
            await GiveBackAsync(payout, cancellationToken);
        }

        return stopped;
    }

    public async Task GiveBackAsync(Payout payout, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payout);
        await payouts.MarkUnpaidAsync(payout.Id.Value, cancellationToken);
        await book.BookAsync(
            new Subject(Subject, payout.Id.Value),
            BookingKind.Undone,
            [new Movement(new Pot(Purpose.OwedToPerson, payout.AccountId), new Pot(Purpose.Payouts), payout.Paisa)],
            cancellationToken);

        if (payout.PlaceId is { } place)
        {
            await places.EndAsync(place, PlaceEnd.Refused, cancellationToken);
        }

        await TellAsync(payout, isSent: false);
    }

    public Task TellAsync(Payout payout, bool isSent)
    {
        ArgumentNullException.ThrowIfNull(payout);
        return publisher.PublishAsync(
            new PayoutFinished(payout.Id.Value, payout.AccountId, payout.Paisa, isSent, clock.GetUtcNow()),
            payout.AccountId.ToString());
    }

    private void Send(Payout payout, PayoutPlace place)
    {
        payout.SendTo(place);
        transfers.Pay(TransferKind.Payout, payout.Id.Value, payout.Paisa, places.ReadReceiver(place));
    }

    private async Task SettleAsync(Guid person, CancellationToken cancellationToken)
    {
        var owedTo = await book.OwedToAsync(person, cancellationToken);
        var owedBy = await book.OwedByAsync(person, cancellationToken);
        var (to, by) = (new Pot(Purpose.OwedToPerson, person), new Pot(Purpose.OwedByPerson, person));
        var movement = owedBy < 0
            ? new Movement(to, by, -owedBy)
            : new Movement(by, to, Math.Max(Math.Min(owedTo, owedBy), 0));
        await book.BookAsync(
            new Subject(Settlement, identifiers.Next()), BookingKind.Settled, [movement], cancellationToken);
    }
}

public sealed class PayoutSent(IPayoutStore payouts, PayoutDesk desk, MoneyBook book) : IDomainEventHandler<TransferEnded>
{
    public async Task HandleAsync(TransferEnded domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        if (domainEvent.Kind != TransferKind.Payout
            || await payouts.FindAsync(domainEvent.SubjectId, cancellationToken) is not { } payout
            || !payout.End(domainEvent.IsSent, domainEvent.OccurredAt))
        {
            return;
        }

        if (!domainEvent.IsSent)
        {
            await desk.GiveBackAsync(payout, cancellationToken);
            return;
        }

        await book.BookAsync(
            new Subject(PayoutDesk.Subject, payout.Id.Value),
            BookingKind.PaidOut,
            [new Movement(new Pot(Purpose.OnTheWay), new Pot(Purpose.Payouts), payout.Paisa)],
            cancellationToken);
        await desk.TellAsync(payout, isSent: true);
    }
}

public sealed class PayoutRound(
    IPayoutStore payouts, PayoutDesk desk, CompanyDesk company, ISettings settings, LocalCalendar calendar, IUnitOfWork work, TimeProvider clock)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var day = calendar.DayOf(clock.GetUtcNow());
        var hour = (await settings.ReadAsync(cancellationToken)).WholeNumber(PaymentsSettings.PayoutHour);

        if (clock.GetUtcNow() < calendar.StartOf(day).AddHours(hour)
            || await payouts.HasRunAsync(day, cancellationToken)
            || !await company.IsReadyAsync(cancellationToken))
        {
            return;
        }

        foreach (var person in await payouts.ListOwedAsync(cancellationToken))
        {
            await work.ExecuteAsync(
                async token =>
                {
                    await desk.PayAsync(person, PayoutOccasion.Daily, token);
                    return Result.Success(Unit.Value);
                },
                keepChangesOnFailure: false,
                cancellationToken);
        }

        await work.ExecuteAsync(
            async token =>
            {
                if (!await payouts.HasRunAsync(day, token))
                {
                    payouts.AddRun(day, clock.GetUtcNow());
                }

                return Result.Success(Unit.Value);
            },
            keepChangesOnFailure: false,
            cancellationToken);
    }
}
