using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Accounts.Application.Recoveries;
using Platform.Accounts.Contracts.Events;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Phones;
using Platform.Accounts.Domain.Recoveries;
using Platform.Accounts.Infrastructure.Persistence;
using Platform.Application;

namespace Platform.Accounts.Infrastructure.Recoveries;

public sealed class RecoveryStore(AccountsContext context) : IRecoveryStore
{
    public Task<Recovery?> FindAsync(RecoveryId id, CancellationToken cancellationToken) =>
        context.Recoveries.SingleOrDefaultAsync(recovery => recovery.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Recovery>> ListOpenAsync(
        AccountId accountId,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        await FindOpen(now).Where(recovery => recovery.AccountId == accountId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Recovery>> ListOpenAsync(
        Guid? after,
        int size,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var open = FindOpen(now).AsNoTracking();
        var last = after is null
            ? null
            : await context.Recoveries.AsNoTracking()
                .SingleOrDefaultAsync(recovery => recovery.Id == new RecoveryId(after.Value), cancellationToken);

        return await (last is null ? open : open.Where(recovery => recovery.RequestedAt > last.RequestedAt))
            .OrderBy(recovery => recovery.RequestedAt)
            .Take(size)
            .ToListAsync(cancellationToken);
    }

    public void Add(Recovery recovery) => context.Recoveries.Add(recovery);

    private IQueryable<Recovery> FindOpen(DateTimeOffset now) =>
        context.Recoveries.Where(recovery => recovery.DecidedAt == null && recovery.ExpiresAt > now);
}

internal sealed class RecoveryMapping : IEntityTypeConfiguration<Recovery>
{
    public void Configure(EntityTypeBuilder<Recovery> builder)
    {
        builder.Ignore(recovery => recovery.NewNumber);
        builder.Property(recovery => recovery.Name).HasMaxLength(PersonName.MaximumLength);
        builder.Property(recovery => recovery.Note).HasMaxLength(RecoveryClaim.MaximumNoteLength);
        builder.HasOne<Account>().WithMany().HasForeignKey(recovery => recovery.AccountId);
        builder.HasOne<Phone>().WithMany().HasForeignKey(recovery => recovery.PhoneId);
        builder.HasIndex(recovery => recovery.RequestedAt);
    }
}

public sealed class RecoveryNoticeConsumer(RecoveryNotice notice) : IEventConsumer<RecoveryNoticeAsked>
{
    public Task HandleAsync(RecoveryNoticeAsked integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return notice.SendAsync(integrationEvent.RecoveryId, cancellationToken);
    }
}
