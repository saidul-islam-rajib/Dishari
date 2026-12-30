using Microsoft.EntityFrameworkCore;
using Platform.Accounts.Domain.Roles;
using Platform.Accounts.Domain.Staff;
using Platform.Accounts.Infrastructure.Persistence;
using Platform.AccountsDecisions.Contracts.Events;
using Platform.Application;

namespace Platform.Accounts.Infrastructure.Access;

public sealed class RightsStamp
{
    public int Id { get; init; }

    public long Version { get; init; }
}

public sealed class RightsAnnouncer(AccountsContext context, IEventPublisher publisher, TimeProvider clock) : IBeforeCommit
{
    private const string OrderingKey = "staff-rights";

    public Task PrepareAsync(CancellationToken cancellationToken) =>
        IsTouched() ? AnnounceAsync(cancellationToken) : Task.CompletedTask;

    public async Task AnnounceAsync(CancellationToken cancellationToken)
    {
        await context.SaveChangesAsync(cancellationToken);
        var version = await TakeVersionAsync(cancellationToken);
        var roles = await context.Roles.AsNoTracking().OrderBy(role => role.Id).ToListAsync(cancellationToken);
        var holders = await context.RoleGrants.AsNoTracking()
            .Where(grant => context.Staff.Any(member => member.AccountId == grant.AccountId && member.State == StaffState.Active))
            .ToListAsync(cancellationToken);
        var accounts = holders.ToLookup(grant => grant.RoleId, grant => grant.AccountId.Value);

        await publisher.PublishAsync(
            new StaffRightsChanged(
                version,
                [
                    .. roles.Where(role => accounts.Contains(role.Id))
                        .Select(role => new HeldRole(role.IsOwner, role.Permissions, [.. accounts[role.Id].Order()])),
                ]),
            OrderingKey);
    }

    private bool IsTouched() => context.ChangeTracker.Entries().Any(entry => entry.Entity switch
    {
        Role or RoleGrant => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted,
        StaffMember => entry.State is EntityState.Added or EntityState.Deleted
            || entry.Property(nameof(StaffMember.State)).IsModified,
        _ => false,
    });

    private async Task<long> TakeVersionAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().ToUnixTimeMilliseconds();
        var versions = await context.Database.SqlQuery<long>(
            $"""
            insert into rights_stamps (id, version) values (1, {now})
            on conflict (id) do update set version = greatest(rights_stamps.version + 1, excluded.version)
            returning version as "Value"
            """).ToListAsync(cancellationToken);
        return versions.Single();
    }
}
