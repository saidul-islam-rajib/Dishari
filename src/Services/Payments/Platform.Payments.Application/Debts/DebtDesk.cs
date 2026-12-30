using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Book;
using Platform.Payments.Application.Charges;
using Platform.Payments.Contracts.Events;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Charges;
using Platform.Payments.Domain.Debts;

namespace Platform.Payments.Application.Debts;

public interface IDebtStore
{
    Task<DebtStand?> FindAsync(Guid earnerId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> ListOutdatedAsync(long limit, int most, CancellationToken cancellationToken);

    void Add(DebtStand stand);
}

public interface IDebtTimes
{
    TimeSpan PayWithin { get; }
}

public sealed record FeesOwed(long Paisa, long LimitPaisa, bool IsOver, Guid? OrderId);

public sealed class DebtDesk(
    IDebtStore stands, MoneyBook book, ISettings settings, IEventPublisher publisher, TimeProvider clock)
{
    public async Task<long> ReadLimitAsync(CancellationToken cancellationToken) =>
        Money.FromTaka((await settings.ReadAsync(cancellationToken)).WholeNumber(PaymentsSettings.DebtLimit));

    public async Task LookAsync(Guid earnerId, CancellationToken cancellationToken)
    {
        var owed = await book.OwedByAsync(earnerId, cancellationToken);
        var isOver = owed > 0 && owed >= await ReadLimitAsync(cancellationToken);

        if (await stands.FindAsync(earnerId, cancellationToken) is not { } stand)
        {
            if (!isOver)
            {
                return;
            }

            stand = new DebtStand(new DebtStandId(earnerId));
            stands.Add(stand);
        }

        if (stand.Change(isOver, clock.GetUtcNow()))
        {
            await publisher.PublishAsync(new FeeDebtChanged(earnerId, isOver, stand.ChangedAt), earnerId.ToString());
        }
    }
}

public sealed class DebtRound(IDebtStore stands, DebtDesk desk, MoneyBook book, IUnitOfWork work)
{
    private const int AtOnce = 200;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        foreach (var earner in await stands.ListOutdatedAsync(
            await desk.ReadLimitAsync(cancellationToken), AtOnce, cancellationToken))
        {
            await work.ExecuteAsync(
                async token =>
                {
                    await book.LockAsync(earner, token);
                    await desk.LookAsync(earner, token);
                    return Result.Success(Unit.Value);
                },
                keepChangesOnFailure: false,
                cancellationToken);
        }
    }
}

public sealed record ReadFeesOwed : IQuery<FeesOwed>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadFeesOwedHandler(DebtDesk desk, MoneyBook book, IChargeStore charges, ICurrentUser user)
    : IRequestHandler<ReadFeesOwed, FeesOwed>
{
    public async Task<Result<FeesOwed>> HandleAsync(ReadFeesOwed request, CancellationToken cancellationToken)
    {
        var earner = user.AccountId!.Value;
        var owed = await book.OwedByAsync(earner, cancellationToken);
        var limit = await desk.ReadLimitAsync(cancellationToken);
        var open = await charges.FindOpenAsync(PayFeesOwedHandler.Kind, earner, cancellationToken);
        return new FeesOwed(Math.Max(owed, 0), limit, owed > 0 && owed >= limit, open?.OrderId);
    }
}

public sealed record PayFeesOwed : ICommand<ChargeView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class PayFeesOwedHandler(
    MoneyBook book,
    IChargeStore charges,
    OwnChargeRoom room,
    IDebtTimes times,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<PayFeesOwed, ChargeView>
{
    public const string Kind = "fee_owed";

    public async Task<Result<ChargeView>> HandleAsync(PayFeesOwed request, CancellationToken cancellationToken)
    {
        var earner = room.AccountId;
        await book.LockAsync(earner, cancellationToken);
        var owed = await book.OwedByAsync(earner, cancellationToken);
        var open = await charges.FindOpenAsync(Kind, earner, cancellationToken);
        var now = clock.GetUtcNow();

        if (open is not null
            && ((open.Paisa == owed && open.CanBePaid(now)) || await IsUsedAsync(open, cancellationToken)))
        {
            return await room.ShowAsync(open, cancellationToken);
        }

        if (owed <= 0)
        {
            return new Error(DebtErrorCodes.NothingOwed, ErrorKind.Conflict);
        }

        (await TakeAsync(open, cancellationToken))?.Withdraw(now);
        var charge = new Charge(
            new ChargeId(identifiers.Next()), Kind, identifiers.Next(), earner, owed, now + times.PayWithin, now);
        charges.Add(charge);
        return await room.ShowAsync(charge, cancellationToken);
    }

    private async Task<bool> IsUsedAsync(Charge open, CancellationToken cancellationToken) =>
        (await charges.ListTriesAsync(open.Id, cancellationToken)).Any(attempt => attempt.State == TryState.Waiting);

    private async Task<Charge?> TakeAsync(Charge? open, CancellationToken cancellationToken) =>
        open is null ? null : await charges.TakeAsync(open.Id, cancellationToken);
}
