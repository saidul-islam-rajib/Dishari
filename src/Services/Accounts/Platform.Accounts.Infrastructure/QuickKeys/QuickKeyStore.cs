using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Accounts.Application.PersonalParts;
using Platform.Accounts.Application.QuickKeys;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Phones;
using Platform.Accounts.Domain.QuickKeys;
using Platform.Accounts.Infrastructure.Persistence;

namespace Platform.Accounts.Infrastructure.QuickKeys;

internal sealed class QuickKeyStore(AccountsContext context) : IQuickKeyStore
{
    public Task<QuickKey?> FindAsync(PhoneId phoneId, CancellationToken cancellationToken) =>
        context.QuickKeys.SingleOrDefaultAsync(key => key.PhoneId == phoneId, cancellationToken);

    public async Task RemoveAsync(AccountId accountId, PhoneId? except, CancellationToken cancellationToken) =>
        context.QuickKeys.RemoveRange(await context.QuickKeys
            .Where(key => key.AccountId == accountId && (except == null || key.PhoneId != except))
            .ToListAsync(cancellationToken));

    public void Add(QuickKey key) => context.QuickKeys.Add(key);

    public void Remove(QuickKey key) => context.QuickKeys.Remove(key);
}

internal sealed class QuickKeyMapping : IEntityTypeConfiguration<QuickKey>
{
    public void Configure(EntityTypeBuilder<QuickKey> builder)
    {
        builder.HasIndex(key => key.PhoneId);
        builder.HasIndex(key => key.AccountId);
        builder.HasOne<Account>().WithMany().HasForeignKey(key => key.AccountId);
        builder.HasOne<Phone>().WithMany().HasForeignKey(key => key.PhoneId);
    }
}

internal sealed class QuickKeyPart(AccountsContext context) : IPersonalPart
{
    public string Name => "quick_keys";

    public Type Entity => typeof(QuickKey);

    public async Task<object?> ReadAsync(AccountId accountId, CancellationToken cancellationToken) =>
        await context.QuickKeys
            .Where(key => key.AccountId == accountId)
            .OrderBy(key => key.CreatedAt)
            .Select(key => new { key.CreatedAt, key.LastUsedAt })
            .ToListAsync(cancellationToken);

    public Task DeleteAsync(AccountId accountId, CancellationToken cancellationToken) =>
        context.QuickKeys.Where(key => key.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
}
