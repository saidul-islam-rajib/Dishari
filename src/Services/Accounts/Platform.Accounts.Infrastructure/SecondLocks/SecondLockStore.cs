using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Accounts.Application.PersonalParts;
using Platform.Accounts.Application.SecondLocks;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.SecondLocks;
using Platform.Accounts.Infrastructure.Persistence;
using Platform.Application;

namespace Platform.Accounts.Infrastructure.SecondLocks;

internal sealed class SecondLockStore(AccountsContext context) : ISecondLockStore
{
    public Task<SecondLock?> FindAsync(AccountId accountId, CancellationToken cancellationToken) =>
        context.SecondLocks.SingleOrDefaultAsync(secondLock => secondLock.AccountId == accountId, cancellationToken);

    public void Add(SecondLock secondLock) => context.SecondLocks.Add(secondLock);

    public void Remove(SecondLock secondLock) => context.SecondLocks.Remove(secondLock);
}

internal sealed class SecondLockMapping : IEntityTypeConfiguration<SecondLock>
{
    public void Configure(EntityTypeBuilder<SecondLock> builder)
    {
        builder.HasIndex(secondLock => secondLock.AccountId).IsUnique();
        builder.PrimitiveCollection(secondLock => secondLock.SpareCodeHashes);
        builder.HasOne<Account>().WithMany().HasForeignKey(secondLock => secondLock.AccountId);
    }
}

internal sealed class SecondLockPart(AccountsContext context, IPersonalData personalData) : IPersonalPart
{
    public string Name => "second_lock";

    public Type Entity => typeof(SecondLock);

    public async Task<object?> ReadAsync(AccountId accountId, CancellationToken cancellationToken) =>
        (await context.SecondLocks.AsNoTracking()
            .Where(secondLock => secondLock.AccountId == accountId && secondLock.TurnedOnAt != null)
            .ToListAsync(cancellationToken))
        .ConvertAll(secondLock => new
        {
            secondLock.TurnedOnAt,
            BackupNumber = secondLock.BackupContent is { } number ? personalData.Reveal(number) : null,
        });

    public Task DeleteAsync(AccountId accountId, CancellationToken cancellationToken) =>
        context.SecondLocks.Where(secondLock => secondLock.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
}
