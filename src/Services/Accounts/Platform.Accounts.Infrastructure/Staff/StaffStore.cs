using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Accounts.Application.Staff;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Staff;
using Platform.Accounts.Infrastructure.Persistence;

namespace Platform.Accounts.Infrastructure.Staff;

internal sealed class StaffStore(AccountsContext context) : IStaffStore
{
    public Task<StaffMember?> FindAsync(AccountId accountId, CancellationToken cancellationToken) =>
        context.Staff.SingleOrDefaultAsync(member => member.AccountId == accountId, cancellationToken);

    public Task<StaffMember?> FindByInvitationAsync(byte[] invitationHash, CancellationToken cancellationToken) =>
        context.Staff.SingleOrDefaultAsync(member => member.InvitationHash == invitationHash, cancellationToken);

    public async Task<IReadOnlyList<StaffRow>> ListAsync(Guid? after, int size, CancellationToken cancellationToken)
    {
        var last = after is null
            ? null
            : await context.Staff.AsNoTracking()
                .SingleOrDefaultAsync(member => member.AccountId == new AccountId(after.Value), cancellationToken);
        var people = context.Staff.AsNoTracking();
        var rows = await (last is null ? people : people.Where(member => member.JoinedAt > last.JoinedAt))
            .OrderBy(member => member.JoinedAt)
            .Take(size)
            .Join(context.Accounts, member => member.AccountId, account => account.Id, (member, account) => new { member, account })
            .ToListAsync(cancellationToken);
        var ids = rows.Select(row => row.account.Id).ToArray();
        var grants = (await context.RoleGrants.AsNoTracking()
            .Where(grant => ids.Contains(grant.AccountId))
            .ToListAsync(cancellationToken)).ToLookup(grant => grant.AccountId, grant => grant.RoleId.Value);

        return
        [
            .. rows.OrderBy(row => row.member.JoinedAt)
                .Select(row => new StaffRow(row.member, row.account, [.. grants[row.account.Id]])),
        ];
    }

    public void Add(StaffMember member) => context.Staff.Add(member);
}

internal sealed class StaffMapping : IEntityTypeConfiguration<StaffMember>
{
    public void Configure(EntityTypeBuilder<StaffMember> builder)
    {
        builder.HasIndex(member => member.AccountId).IsUnique();
        builder.HasIndex(member => member.InvitationHash).IsUnique();
        builder.HasIndex(member => member.JoinedAt);
        builder.Property(member => member.State).HasConversion<string>();
        builder.PrimitiveCollection(member => member.SpareCodeHashes);
        builder.HasOne<Account>().WithMany().HasForeignKey(member => member.AccountId);
    }
}
