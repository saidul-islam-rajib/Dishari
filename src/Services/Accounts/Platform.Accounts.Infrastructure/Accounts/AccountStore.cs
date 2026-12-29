using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Infrastructure.Persistence;

namespace Platform.Accounts.Infrastructure.Accounts;

internal sealed class AccountStore(AccountsContext context) : IAccountStore
{
    public Task<Account?> FindAsync(AccountId id, CancellationToken cancellationToken) =>
        context.Accounts.SingleOrDefaultAsync(account => account.Id == id, cancellationToken);

    public Task<Account?> FindLockedAsync(AccountId id, CancellationToken cancellationToken) =>
        context.Accounts
            .FromSql($"select *, xmin from accounts where id = {id.Value} for update")
            .SingleOrDefaultAsync(cancellationToken);

    public Task<Account?> FindByNumberAsync(byte[] index, CancellationToken cancellationToken) =>
        context.Accounts.SingleOrDefaultAsync(account => account.NumberIndex == index, cancellationToken);

    public Task<Account?> FindByContactAsync(ContactKind kind, byte[] index, CancellationToken cancellationToken) =>
        kind == ContactKind.Email
            ? context.Accounts.SingleOrDefaultAsync(account => account.EmailIndex == index, cancellationToken)
            : FindByNumberAsync(index, cancellationToken);

    public async Task<IReadOnlyDictionary<AccountId, string>> ReadNamesAsync(
        IReadOnlyList<AccountId> ids,
        CancellationToken cancellationToken) =>
        await context.Accounts.AsNoTracking()
            .Where(account => ids.Contains(account.Id))
            .ToDictionaryAsync(account => account.Id, account => account.Name, cancellationToken);

    public void Add(Account account) => context.Accounts.Add(account);

    public void Remove(Account account) => context.Accounts.Remove(account);
}

internal sealed class AccountMapping : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.HasIndex(account => account.NumberIndex).IsUnique();
        builder.HasIndex(account => account.EmailIndex).IsUnique();
        builder.Property(account => account.Name).HasMaxLength(PersonName.MaximumLength);
    }
}
