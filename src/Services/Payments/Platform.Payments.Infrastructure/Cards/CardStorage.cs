using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Platform.Payments.Application.Cards;
using Platform.Payments.Domain.Cards;
using Platform.Payments.Infrastructure.Persistence;
using Platform.Payments.Infrastructure.Transfers;
using Platform.Persistence;

namespace Platform.Payments.Infrastructure.Cards;

internal sealed class CardStore(PaymentsContext context) : ICardStore
{
    public async Task<IReadOnlyList<SavedCard>> ListAsync(Guid accountId, CancellationToken cancellationToken) =>
        await context.SavedCards.Where(card => card.AccountId == accountId).ToListAsync(cancellationToken);

    public Task<SavedCard?> FindAsync(Guid id, Guid accountId, CancellationToken cancellationToken) =>
        context.SavedCards.SingleOrDefaultAsync(
            card => card.Id == new SavedCardId(id) && card.AccountId == accountId && card.RemovedAt == null, cancellationToken);

    public Task<bool> HasAsync(Guid accountId, byte[] codeIndex, CancellationToken cancellationToken) =>
        context.SavedCards.AnyAsync(
            card => card.AccountId == accountId && card.CodeIndex == codeIndex && card.RemovedAt == null, cancellationToken);

    public async Task<IReadOnlyList<SavedCard>> ListRemovedAsync(
        DateTimeOffset now, int most, CancellationToken cancellationToken) =>
        await context.SavedCards.Where(card => card.NextAt <= now).OrderBy(card => card.NextAt).Take(most)
            .ToListAsync(cancellationToken);

    public void Add(SavedCard card) => context.SavedCards.Add(card);

    public void Drop(SavedCard card) => context.SavedCards.Remove(card);
}

public sealed class CardWatch(
    IServiceScopeFactory scopes, AskingOptions options, TimeProvider clock, ILogger<CardWatch> logger)
    : RepeatedWork(scopes, options.LookEvery!.Value, clock, logger)
{
    protected override Task WorkAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<CardRound>().RunAsync(cancellationToken);
}

internal sealed class SavedCardMapping : IEntityTypeConfiguration<SavedCard>
{
    public void Configure(EntityTypeBuilder<SavedCard> builder)
    {
        builder.HasIndex(card => new { card.AccountId, card.CodeIndex }).IsUnique().HasFilter("removed_at is null");
        builder.HasIndex(card => card.NextAt);
    }
}
