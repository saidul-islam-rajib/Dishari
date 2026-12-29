using Platform.Accounts.Application.Access;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Roles;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Roles;

public interface IRoleStore
{
    Task<Role?> FindAsync(RoleId id, CancellationToken cancellationToken);

    Task<bool> IsNameTakenAsync(RoleName name, RoleId? except, CancellationToken cancellationToken);

    Task<IReadOnlyList<Role>> ListAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<Role>> ListOfAsync(AccountId accountId, CancellationToken cancellationToken);

    Task<RoleGrant?> FindGrantAsync(RoleId roleId, AccountId accountId, CancellationToken cancellationToken);

    void Add(Role role);

    void Add(RoleGrant grant);

    void Remove(Role role);

    void Remove(RoleGrant grant);
}

public sealed class RoleAccess(IRoleStore roles, IPermissionCatalog catalog, ICurrentUser user) : IPermissionChecker
{
    public async Task<bool> IsAllowedAsync(Guid accountId, string permission, CancellationToken cancellationToken) =>
        (await ReadAsync(new AccountId(accountId), cancellationToken)).Contains(permission);

    public async Task<IReadOnlyList<string>> ReadAsync(AccountId accountId, CancellationToken cancellationToken)
    {
        var held = await roles.ListOfAsync(accountId, cancellationToken);
        var all = await catalog.ReadAsync(cancellationToken);

        return held.Any(role => role.IsOwner)
            ? all
            : [.. held.SelectMany(role => role.Permissions).Intersect(all)];
    }

    public async Task<Result<Unit>> CheckReachAsync(
        bool ownerRole,
        IEnumerable<string> permissions,
        CancellationToken cancellationToken)
    {
        var own = await roles.ListOfAsync(new AccountId(user.AccountId!.Value), cancellationToken);

        return own.Any(role => role.IsOwner)
            || (!ownerRole && !permissions.Except(own.SelectMany(role => role.Permissions)).Any())
                ? Unit.Value
                : new Error(RoleErrorCodes.BeyondOwn, ErrorKind.Forbidden);
    }
}
