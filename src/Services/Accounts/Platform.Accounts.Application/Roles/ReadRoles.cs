using Platform.Accounts.Application.Access;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Roles;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Roles;

public sealed record RoleView(
    Guid Id,
    string Name,
    IReadOnlyList<string> Permissions,
    bool IsOwner,
    int People,
    int Version)
{
    public static RoleView From(Role role, IReadOnlyList<string> all)
    {
        ArgumentNullException.ThrowIfNull(role);
        var permissions = role.IsOwner ? all : role.Permissions;
        return new RoleView(role.Id.Value, role.Name, permissions, role.IsOwner, role.People, role.Version);
    }
}

public sealed record RoleList(IReadOnlyList<RoleView> Roles, IReadOnlyList<string> Permissions);

public sealed record ListRoles : IQuery<RoleList>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewRoles);
}

public sealed class ListRolesHandler(IRoleStore roles, IPermissionCatalog catalog) : IRequestHandler<ListRoles, RoleList>
{
    public async Task<Result<RoleList>> HandleAsync(ListRoles request, CancellationToken cancellationToken)
    {
        var all = await catalog.ReadAsync(cancellationToken);
        return new RoleList([.. (await roles.ListAsync(cancellationToken)).Select(role => RoleView.From(role, all))], all);
    }
}

public sealed record ListOwnPermissions : IQuery<IReadOnlyList<string>>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ListOwnPermissionsHandler(RoleAccess access, ICurrentUser user)
    : IRequestHandler<ListOwnPermissions, IReadOnlyList<string>>
{
    public async Task<Result<IReadOnlyList<string>>> HandleAsync(
        ListOwnPermissions request,
        CancellationToken cancellationToken) =>
        Result.Success(await access.ReadAsync(new AccountId(user.AccountId!.Value), cancellationToken));
}
