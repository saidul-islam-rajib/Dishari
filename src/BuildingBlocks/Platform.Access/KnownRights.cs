using Microsoft.EntityFrameworkCore;
using Platform.AccountsDecisions.Contracts.Events;
using Platform.Application;
using Platform.Persistence;

namespace Platform.Access;

public sealed class RightsCopy
{
    public const int OnlyId = 1;

    public int Id { get; init; } = OnlyId;

    public required long Version { get; set; }

    public required IReadOnlyList<HeldRole> Roles { get; set; }
}

public sealed class EndedSession
{
    public required Guid SessionId { get; init; }

    public required DateTimeOffset EndedAt { get; init; }
}

public static class AccessMapping
{
    public static ModelBuilder HasKnownRights(this ModelBuilder model)
    {
        ArgumentNullException.ThrowIfNull(model);
        model.Entity<RightsCopy>(copy =>
        {
            copy.ToTable("KnownRights");
            copy.Property(entity => entity.Id).ValueGeneratedNever();
            copy.Property(entity => entity.Version).IsConcurrencyToken();
            copy.Property(entity => entity.Roles).HasJson();
        });
        model.Entity<EndedSession>(session =>
        {
            session.ToTable("EndedSessions");
            session.HasKey(entity => entity.SessionId);
            session.HasIndex(entity => entity.EndedAt);
        });
        return model;
    }
}

public interface IKnownRights
{
    Task KeepAsync(StaffRightsChanged change, CancellationToken cancellationToken);

    Task KeepAsync(SessionClosed closed, CancellationToken cancellationToken);
}

public sealed class KnownRights<TContext>(TContext context, AccessOptions options, TimeProvider clock)
    : IKnownRights, IPermissionChecker, IStaffFinder, IOpenSessions
    where TContext : DbContext
{
    public async Task KeepAsync(StaffRightsChanged change, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(change);
        var known = await context.Set<RightsCopy>().FindAsync([RightsCopy.OnlyId], cancellationToken);

        if (known?.Version >= change.Version)
        {
            return;
        }

        if (known is null)
        {
            context.Add(new RightsCopy { Version = change.Version, Roles = change.Roles });
        }
        else
        {
            known.Version = change.Version;
            known.Roles = change.Roles;
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task KeepAsync(SessionClosed closed, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(closed);
        var before = clock.GetUtcNow() - options.KeepEndedSessions!.Value;
        await context.Set<EndedSession>().Where(session => session.EndedAt < before).ExecuteDeleteAsync(cancellationToken);

        if (closed.ClosedAt >= before && await IsOpenAsync(closed.SessionId, cancellationToken))
        {
            context.Add(new EndedSession { SessionId = closed.SessionId, EndedAt = closed.ClosedAt });
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<bool> IsAllowedAsync(Guid accountId, string permission, CancellationToken cancellationToken) =>
        (await ListAllowedAsync(permission, cancellationToken)).Contains(accountId);

    public async Task<IReadOnlyList<Guid>> ListAllowedAsync(string permission, CancellationToken cancellationToken) =>
        await context.Set<RightsCopy>().AsNoTracking().SingleOrDefaultAsync(cancellationToken) is { } known
            ? [.. known.Roles.Where(role => role.HoldsAll || role.Permissions.Contains(permission))
                .SelectMany(role => role.Accounts).Distinct()]
            : [];

    public async Task<bool> IsOpenAsync(Guid sessionId, CancellationToken cancellationToken) =>
        !await context.Set<EndedSession>().AnyAsync(session => session.SessionId == sessionId, cancellationToken);
}
