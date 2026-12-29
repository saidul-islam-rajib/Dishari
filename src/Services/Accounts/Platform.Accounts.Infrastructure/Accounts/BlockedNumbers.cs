using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Accounts.Application.PersonalParts;
using Platform.Accounts.Contracts.Events;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Infrastructure.Persistence;
using Platform.Application;
using Platform.Evidence.Contracts.Events;

namespace Platform.Accounts.Infrastructure.Accounts;

public sealed class RiderBlockConsumer(AccountsContext context) : IEventConsumer<RiderBlockChanged>
{
    public async Task HandleAsync(RiderBlockChanged integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var id = new AccountId(integrationEvent.AccountId);

        if (!integrationEvent.Blocked)
        {
            await context.BlockedNumbers.Where(number => number.AccountId == id).ExecuteDeleteAsync(cancellationToken);
            return;
        }

        var index = await context.Accounts
            .Where(account => account.Id == id)
            .Select(account => account.NumberIndex)
            .SingleOrDefaultAsync(cancellationToken);

        if (index is null)
        {
            return;
        }

        if (await context.BlockedNumbers.FindAsync([index], cancellationToken) is { } known)
        {
            known.GoTo(id);
        }
        else
        {
            context.BlockedNumbers.Add(new BlockedNumber(index, id));
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}

public sealed class BlockedNumberWatch(AccountsContext context, IEventPublisher publisher) : IBeforeCommit
{
    public async Task PrepareAsync(CancellationToken cancellationToken)
    {
        Account[] moved =
        [
            .. context.ChangeTracker.Entries<Account>()
                .Where(entry => entry.State == EntityState.Added
                    || (entry.State == EntityState.Modified && entry.Property(account => account.NumberIndex).IsModified))
                .Select(entry => entry.Entity)
                .Where(account => account.NumberIndex is not null),
        ];

        foreach (var account in moved)
        {
            await FollowAsync(account, account.NumberIndex!, cancellationToken);
        }
    }

    private async Task FollowAsync(Account account, byte[] index, CancellationToken cancellationToken)
    {
        if (await context.BlockedNumbers.FindAsync([index], cancellationToken) is { } blocked)
        {
            if (blocked.AccountId != account.Id)
            {
                await publisher.PublishAsync(
                    new BlockedNumberUsed(account.Id.Value, blocked.AccountId.Value), account.Id.Value.ToString());
            }
        }
        else if (await context.BlockedNumbers.AnyAsync(number => number.AccountId == account.Id, cancellationToken))
        {
            context.BlockedNumbers.Add(new BlockedNumber(index, account.Id));
        }
    }
}

internal sealed class BlockedNumberPart(AccountsContext context) : IPersonalPart
{
    public string Name => "blockedNumber";

    public Type Entity => typeof(BlockedNumber);

    public async Task<object?> ReadAsync(AccountId accountId, CancellationToken cancellationToken) =>
        await context.BlockedNumbers
            .Where(number => number.AccountId == accountId)
            .Select(number => new { Blocked = true })
            .ToListAsync(cancellationToken);

    public Task DeleteAsync(AccountId accountId, CancellationToken cancellationToken) => Task.CompletedTask;
}

internal sealed class BlockedNumberMapping : IEntityTypeConfiguration<BlockedNumber>
{
    public void Configure(EntityTypeBuilder<BlockedNumber> builder)
    {
        builder.HasKey(number => number.NumberIndex);
        builder.HasIndex(number => number.AccountId);
    }
}
