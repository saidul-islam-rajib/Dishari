using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Accounts.Application.Roles;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Roles;
using Platform.Accounts.Infrastructure.Persistence;

namespace Platform.Accounts.Infrastructure.Roles;

internal sealed class RoleStore(AccountsContext context) : IRoleStore
{
    public Task<Role?> FindAsync(RoleId id, CancellationToken cancellationToken) =>
        context.Roles.SingleOrDefaultAsync(role => role.Id == id, cancellationToken);

    public Task<bool> IsNameTakenAsync(RoleName name, RoleId? except, CancellationToken cancellationToken) =>
        context.Roles.AnyAsync(role => role.NameKey == name.Key && role.Id != except, cancellationToken);

    public async Task<IReadOnlyList<Role>> ListAsync(CancellationToken cancellationToken) =>
        await context.Roles.AsNoTracking().OrderBy(role => role.NameKey).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Role>> ListOfAsync(AccountId accountId, CancellationToken cancellationToken) =>
        await context.Roles.AsNoTracking()
            .Where(role => context.RoleGrants.Any(grant => grant.RoleId == role.Id && grant.AccountId == accountId))
            .ToListAsync(cancellationToken);

    public Task<RoleGrant?> FindGrantAsync(RoleId roleId, AccountId accountId, CancellationToken cancellationToken) =>
        context.RoleGrants.SingleOrDefaultAsync(
            grant => grant.RoleId == roleId && grant.AccountId == accountId, cancellationToken);

    public void Add(Role role) => context.Roles.Add(role);

    public void Add(RoleGrant grant) => context.RoleGrants.Add(grant);

    public void Remove(Role role) => context.Roles.Remove(role);

    public void Remove(RoleGrant grant) => context.RoleGrants.Remove(grant);
}

internal sealed class RoleMapping : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.HasIndex(role => role.NameKey).IsUnique();
        builder.HasIndex(role => role.IsOwner).IsUnique().HasFilter("is_owner");
        builder.Property(role => role.Name).HasMaxLength(RoleName.MaximumLength);
        builder.PrimitiveCollection(role => role.Permissions);
    }
}

internal sealed class RoleGrantMapping : IEntityTypeConfiguration<RoleGrant>
{
    public void Configure(EntityTypeBuilder<RoleGrant> builder)
    {
        builder.HasKey(grant => new { grant.AccountId, grant.RoleId });
        builder.HasOne<Role>().WithMany().HasForeignKey(grant => grant.RoleId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Account>().WithMany().HasForeignKey(grant => grant.AccountId);
    }
}
