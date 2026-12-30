using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Book;
using Platform.Payments.Application.Cards;
using Platform.Payments.Application.Payouts;
using Platform.Payments.Domain.Leaving;
using Platform.Payments.Domain.Payouts;

namespace Platform.Payments.Application.Leaving;

public interface ILeavingStore
{
    Task<ClosedAccount?> FindAsync(Guid accountId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> ListOpenAsync(CancellationToken cancellationToken);

    Task<bool> HasMoneyComingAsync(Guid accountId, CancellationToken cancellationToken);

    void Add(ClosedAccount account);
}

public sealed class LeavingDesk(
    ILeavingStore leaving,
    MoneyBook book,
    CardDesk cards,
    PayoutDesk payouts,
    IPayoutStore payoutStore,
    IPlaceStore places,
    ISettings settings,
    TimeProvider clock)
{
    private static readonly HashSet<string> _waits =
        [PayoutErrorCodes.PlaceWaits, PayoutErrorCodes.OneOnItsWay, PayoutErrorCodes.Closed];

    public async Task CloseAsync(Guid accountId, CancellationToken cancellationToken)
    {
        await book.LockAsync(accountId, cancellationToken);

        if (await leaving.FindAsync(accountId, cancellationToken) is not null)
        {
            return;
        }

        var account = new ClosedAccount(new ClosedAccountId(accountId), clock.GetUtcNow());
        leaving.Add(account);
        await cards.RemoveAllAsync(accountId, cancellationToken);
        await LookAsync(account, cancellationToken);
    }

    public async Task LookAsync(Guid accountId, CancellationToken cancellationToken)
    {
        await book.LockAsync(accountId, cancellationToken);

        if (await leaving.FindAsync(accountId, cancellationToken) is { EndedAt: null } account)
        {
            await LookAsync(account, cancellationToken);
        }
    }

    private async Task LookAsync(ClosedAccount account, CancellationToken cancellationToken)
    {
        var person = account.Id.Value;
        var days = (await settings.ReadAsync(cancellationToken)).WholeNumber(PaymentsSettings.LeavingDays);
        var isLate = account.ClosedAt.AddDays(days) <= clock.GetUtcNow();

        if (await payoutStore.HasLivingAsync(person, cancellationToken) || (!isLate && await MustWaitAsync(person, cancellationToken)))
        {
            return;
        }

        await places.DropAllAsync(person, cancellationToken);
        account.End(clock.GetUtcNow());
    }

    private async Task<bool> MustWaitAsync(Guid person, CancellationToken cancellationToken)
    {
        if (await leaving.HasMoneyComingAsync(person, cancellationToken))
        {
            return true;
        }

        var paid = await payouts.PayAsync(person, PayoutOccasion.Leaving, cancellationToken);
        return paid.Succeeded || paid.Errors.Any(error => _waits.Contains(error.Code));
    }
}

public sealed class LeavingRound(ILeavingStore leaving, LeavingDesk desk, IUnitOfWork work)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        foreach (var account in await leaving.ListOpenAsync(cancellationToken))
        {
            await work.ExecuteAsync(
                async token =>
                {
                    await desk.LookAsync(account, token);
                    return Result.Success(Unit.Value);
                },
                keepChangesOnFailure: false,
                cancellationToken);
        }
    }
}
