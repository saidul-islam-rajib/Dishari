using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Book;
using Platform.Payments.Application.Earnings;
using Platform.Payments.Application.Ways;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Payouts;

namespace Platform.Payments.Application.Payouts;

public sealed record OwnPayout(
    Guid Id, long Paisa, PayoutState State, string? Way, string? LastDigits, DateTimeOffset MadeAt, DateTimeOffset? EndedAt);

public sealed record PlaceWay(string Key, IReadOnlyList<string> Fields);

public sealed record OwnMoney(
    long OwedPaisa,
    long FeesPaisa,
    long FinesPaisa,
    long ReadyPaisa,
    long LeastPaisa,
    OwnPlaces Places,
    IReadOnlyList<PlaceWay> Ways,
    Page<OwnPayout> Payouts);

public sealed class OwnMoneyRoom(
    MoneyBook book,
    IEarningStore earnings,
    IPayoutStore payouts,
    PlaceDesk places,
    IPayWays ways,
    ISettings settings,
    ICurrentUser user)
{
    public Guid AccountId => user.AccountId!.Value;

    public async Task<OwnMoney> ShowAsync(Guid? after, int size, CancellationToken cancellationToken)
    {
        var owed = await book.OwedToAsync(AccountId, cancellationToken);
        var fees = await book.OwedByAsync(AccountId, cancellationToken);
        var rest = owed - fees;
        var fines = 0L;

        foreach (var fine in await earnings.ListOpenFinesAsync(AccountId, cancellationToken))
        {
            if (fine.Paisa > rest - fines)
            {
                break;
            }

            fines += fine.Paisa;
        }

        var least = Money.FromTaka((await settings.ReadAsync(cancellationToken)).WholeNumber(PaymentsSettings.PayoutLeast));
        var found = await payouts.ListAsync(new PayoutFilter(AccountId, null, after), size + 1, cancellationToken);
        return new OwnMoney(
            owed,
            fees,
            fines,
            Math.Max(rest - fines, 0),
            least,
            await places.ShowAsync(AccountId, cancellationToken),
            [.. ways.All.Where(way => way.Receives).Select(way => new PlaceWay(way.Key, way.Fields))],
            found.Select(payout => new OwnPayout(
                payout.Id.Value, payout.Paisa, payout.State, payout.Way, payout.LastDigits, payout.MadeAt, payout.EndedAt)).ToPage(size));
    }
}

public sealed record ReadOwnMoney(Guid? After, int? Size) : IQuery<OwnMoney>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadOwnMoneyValidator : AbstractValidator<ReadOwnMoney>
{
    public ReadOwnMoneyValidator() => RuleFor(request => request.Size).IsPageSize();
}

public sealed class ReadOwnMoneyHandler(OwnMoneyRoom room) : IRequestHandler<ReadOwnMoney, OwnMoney>
{
    public async Task<Result<OwnMoney>> HandleAsync(ReadOwnMoney request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await room.ShowAsync(request.After, request.Size ?? PageSize.Default, cancellationToken);
    }
}

public sealed record AskPayout : ICommand<OwnMoney>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class AskPayoutHandler(PayoutDesk desk, OwnMoneyRoom room) : IRequestHandler<AskPayout, OwnMoney>
{
    public async Task<Result<OwnMoney>> HandleAsync(AskPayout request, CancellationToken cancellationToken)
    {
        var asked = await desk.PayAsync(room.AccountId, PayoutOccasion.Asked, cancellationToken);
        return asked.Succeeded
            ? await room.ShowAsync(null, PageSize.Default, cancellationToken)
            : Result.Failure<OwnMoney>(asked.Errors);
    }
}
