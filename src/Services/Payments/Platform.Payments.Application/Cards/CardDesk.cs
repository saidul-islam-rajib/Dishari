using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Leaving;
using Platform.Payments.Application.Transfers;
using Platform.Payments.Domain.Cards;

namespace Platform.Payments.Application.Cards;

public interface ICardStore
{
    Task<IReadOnlyList<SavedCard>> ListAsync(Guid accountId, CancellationToken cancellationToken);

    Task<SavedCard?> FindAsync(Guid id, Guid accountId, CancellationToken cancellationToken);

    Task<bool> HasAsync(Guid accountId, byte[] codeIndex, CancellationToken cancellationToken);

    Task<IReadOnlyList<SavedCard>> ListRemovedAsync(DateTimeOffset now, int most, CancellationToken cancellationToken);

    void Add(SavedCard card);

    void Drop(SavedCard card);
}

public sealed record CardView(Guid Id, string Way, string LastDigits, DateTimeOffset SavedAt);

public sealed class CardDesk(
    ICardStore cards, ILeavingStore leaving, IPersonalData personalData, IIdentifierSource identifiers, TimeProvider clock)
{
    public async Task KeepAsync(Guid accountId, string way, CompanyCard card, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(card);
        var index = personalData.Index(card.Code);

        if (await cards.HasAsync(accountId, index, cancellationToken))
        {
            return;
        }

        var kept = new SavedCard(
            new SavedCardId(identifiers.Next()),
            accountId,
            way,
            personalData.Protect(card.Code),
            index,
            card.LastDigits,
            clock.GetUtcNow());
        cards.Add(kept);

        if (await leaving.FindAsync(accountId, cancellationToken) is not null)
        {
            kept.Remove(clock.GetUtcNow());
        }
    }

    public async Task<string?> ReadCodeAsync(Guid id, Guid accountId, string way, CancellationToken cancellationToken) =>
        await cards.FindAsync(id, accountId, cancellationToken) is { } card && card.Way == way
            ? personalData.Reveal(card.CodeContent)
            : null;

    public async Task RemoveAllAsync(Guid accountId, CancellationToken cancellationToken)
    {
        foreach (var card in await cards.ListAsync(accountId, cancellationToken))
        {
            card.Remove(clock.GetUtcNow());
        }
    }

    public async Task<IReadOnlyList<CardView>> ShowAsync(Guid accountId, CancellationToken cancellationToken) =>
        [.. (await cards.ListAsync(accountId, cancellationToken))
            .Where(card => card.RemovedAt is null)
            .OrderByDescending(card => card.SavedAt)
            .Select(card => new CardView(card.Id.Value, card.Way, card.LastDigits, card.SavedAt))];
}

public sealed class CardRound(
    ICardStore cards, IPaymentCompany company, IPersonalData personalData, IPauses pauses, IUnitOfWork work, TimeProvider clock)
{
    private const int AtOnce = 50;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        if (!company.IsOpen)
        {
            return;
        }

        await work.ExecuteAsync(
            async token =>
            {
                foreach (var card in await cards.ListRemovedAsync(clock.GetUtcNow(), AtOnce, token))
                {
                    await ForgetAsync(card, token);
                }

                return Result.Success(Unit.Value);
            },
            keepChangesOnFailure: false,
            cancellationToken);
    }

    private async Task ForgetAsync(SavedCard card, CancellationToken cancellationToken)
    {
        try
        {
            await company.ForgetCardAsync(personalData.Reveal(card.CodeContent), cancellationToken);
            cards.Drop(card);
        }
        catch (Exception exception) when (exception is HttpRequestException or TimeoutException)
        {
            card.Wait(clock.GetUtcNow() + pauses.After(card.Asked));
        }
    }
}
