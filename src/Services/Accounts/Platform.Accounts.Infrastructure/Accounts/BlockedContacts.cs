using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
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
            await context.BlockedContacts.Where(contact => contact.AccountId == id).ExecuteDeleteAsync(cancellationToken);
            return;
        }

        var found = await context.Accounts
            .Where(account => account.Id == id)
            .Select(account => new { account.NumberIndex, account.EmailIndex })
            .SingleOrDefaultAsync(cancellationToken);

        foreach (var index in new[] { found?.NumberIndex, found?.EmailIndex }.OfType<byte[]>())
        {
            if (await context.BlockedContacts.FindAsync([index], cancellationToken) is { } known)
            {
                known.GoTo(id);
            }
            else
            {
                context.BlockedContacts.Add(new BlockedContact(index, id));
            }
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}

public sealed class BlockedContactWatch(AccountsContext context, IEventPublisher publisher) : IBeforeCommit
{
    public async Task PrepareAsync(CancellationToken cancellationToken)
    {
        (Account Account, byte[] Index)[] moved =
        [
            .. context.ChangeTracker.Entries<Account>()
                .SelectMany(entry => FindNew(entry, account => account.NumberIndex)
                    .Concat(FindNew(entry, account => account.EmailIndex))
                    .Select(index => (entry.Entity, index))),
        ];

        foreach (var (account, index) in moved)
        {
            await FollowAsync(account, index, cancellationToken);
        }
    }

    private static IEnumerable<byte[]> FindNew(EntityEntry<Account> entry, Expression<Func<Account, byte[]?>> contact)
    {
        var property = entry.Property(contact);
        var isNew = entry.State == EntityState.Added || (entry.State == EntityState.Modified && property.IsModified);
        return isNew && property.CurrentValue is { } index ? [index] : [];
    }

    private async Task FollowAsync(Account account, byte[] index, CancellationToken cancellationToken)
    {
        if (await context.BlockedContacts.FindAsync([index], cancellationToken) is { } blocked)
        {
            if (blocked.AccountId != account.Id)
            {
                await publisher.PublishAsync(
                    new BlockedContactUsed(account.Id.Value, blocked.AccountId.Value), account.Id.Value.ToString());
            }
        }
        else if (await context.BlockedContacts.AnyAsync(contact => contact.AccountId == account.Id, cancellationToken))
        {
            context.BlockedContacts.Add(new BlockedContact(index, account.Id));
        }
    }
}

internal sealed class BlockedContactPart(AccountsContext context) : IPersonalPart
{
    public string Name => "blockedContact";

    public Type Entity => typeof(BlockedContact);

    public async Task<object?> ReadAsync(AccountId accountId, CancellationToken cancellationToken) =>
        await context.BlockedContacts
            .Where(contact => contact.AccountId == accountId)
            .Select(contact => new { Blocked = true })
            .ToListAsync(cancellationToken);

    public Task DeleteAsync(AccountId accountId, CancellationToken cancellationToken) => Task.CompletedTask;
}

internal sealed class BlockedContactMapping : IEntityTypeConfiguration<BlockedContact>
{
    public void Configure(EntityTypeBuilder<BlockedContact> builder)
    {
        builder.HasKey(contact => contact.ContactIndex);
        builder.HasIndex(contact => contact.AccountId);
    }
}
