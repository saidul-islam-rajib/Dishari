using Platform.Application;
using Platform.Domain;
using Platform.Payments.Domain.Cards;

namespace Platform.Payments.Application.Cards;

public sealed record ListOwnCards : IQuery<IReadOnlyList<CardView>>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ListOwnCardsHandler(CardDesk desk, ICurrentUser user) : IRequestHandler<ListOwnCards, IReadOnlyList<CardView>>
{
    public async Task<Result<IReadOnlyList<CardView>>> HandleAsync(ListOwnCards request, CancellationToken cancellationToken) =>
        Result.Success(await desk.ShowAsync(user.AccountId!.Value, cancellationToken));
}

public sealed record RemoveCard(Guid Id) : ICommand<IReadOnlyList<CardView>>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class RemoveCardHandler(ICardStore cards, CardDesk desk, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<RemoveCard, IReadOnlyList<CardView>>
{
    public async Task<Result<IReadOnlyList<CardView>>> HandleAsync(RemoveCard request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await cards.FindAsync(request.Id, user.AccountId!.Value, cancellationToken) is not { } card)
        {
            return new Error(CardErrorCodes.Unknown, ErrorKind.NotFound);
        }

        card.Remove(clock.GetUtcNow());
        return Result.Success(await desk.ShowAsync(user.AccountId!.Value, cancellationToken));
    }
}
