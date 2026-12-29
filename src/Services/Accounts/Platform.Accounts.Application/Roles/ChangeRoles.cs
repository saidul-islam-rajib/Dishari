using Platform.Accounts.Application.Access;
using Platform.Accounts.Domain.Roles;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Roles;

public sealed record CreateRole(string? Name, IReadOnlyList<string>? Permissions, string? Reason)
    : ICommand<RoleView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Application.Access.Permissions.ChangeRoles);

    public AuditSubject Audit => new("roles.create", Name ?? string.Empty, Reason);
}

public sealed record ChangeRole(Guid RoleId, string? Name, IReadOnlyList<string>? Permissions, int Version, string? Reason)
    : ICommand<RoleView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Application.Access.Permissions.ChangeRoles);

    public AuditSubject Audit => new("roles.change", RoleId.ToString(), Reason);
}

public sealed record DeleteRole(Guid RoleId, bool RemoveFromPeople, string? Reason) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Application.Access.Permissions.ChangeRoles);

    public AuditSubject Audit => new("roles.delete", RoleId.ToString(), Reason);
}

public sealed class RoleDetails(IRoleStore roles, IPermissionCatalog catalog, RoleAccess access)
{
    public async Task<Result<RoleName>> CheckAsync(
        string? givenName,
        IReadOnlyList<string>? permissions,
        RoleId? except,
        CancellationToken cancellationToken)
    {
        var name = RoleName.Create(givenName);
        var unknown = (permissions ?? []).Except(await catalog.ReadAsync(cancellationToken)).Any();

        if (!name.Succeeded || unknown)
        {
            return Result.Failure<RoleName>(
            [
                .. name.Errors,
                .. unknown
                    ? [new Error(RoleErrorCodes.UnknownPermission, ErrorKind.Invalid, "permissions")]
                    : Array.Empty<Error>(),
            ]);
        }

        if (await roles.IsNameTakenAsync(name.Value, except, cancellationToken))
        {
            return new Error(RoleErrorCodes.NameTaken, ErrorKind.Conflict, "name");
        }

        var reach = await access.CheckReachAsync(ownerRole: false, permissions ?? [], cancellationToken);
        return reach.Succeeded ? name : Result.Failure<RoleName>(reach.Errors);
    }
}

public sealed class CreateRoleHandler(IRoleStore roles, RoleDetails details, IIdentifierSource identifiers)
    : IRequestHandler<CreateRole, RoleView>
{
    public async Task<Result<RoleView>> HandleAsync(CreateRole request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var name = await details.CheckAsync(request.Name, request.Permissions, except: null, cancellationToken);

        if (!name.Succeeded)
        {
            return Result.Failure<RoleView>(name.Errors);
        }

        var role = Role.Create(new RoleId(identifiers.Next()), name.Value, request.Permissions ?? []);
        roles.Add(role);
        return RoleView.From(role, role.Permissions);
    }
}

public sealed class ChangeRoleHandler(IRoleStore roles, RoleDetails details, RoleAccess access)
    : IRequestHandler<ChangeRole, RoleView>
{
    public async Task<Result<RoleView>> HandleAsync(ChangeRole request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await roles.FindAsync(new RoleId(request.RoleId), cancellationToken) is not { } role)
        {
            return new Error(RoleErrorCodes.Unknown, ErrorKind.NotFound, "roleId");
        }

        if (role.Version != request.Version)
        {
            return new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict);
        }

        var reach = await access.CheckReachAsync(role.IsOwner, role.Permissions, cancellationToken);
        var name = reach.Succeeded
            ? await details.CheckAsync(request.Name, request.Permissions, role.Id, cancellationToken)
            : Result.Failure<RoleName>(reach.Errors);
        var changed = name.Succeeded
            ? role.Change(name.Value, request.Permissions ?? [])
            : Result.Failure<Unit>(name.Errors);

        return changed.Succeeded ? RoleView.From(role, role.Permissions) : Result.Failure<RoleView>(changed.Errors);
    }
}

public sealed class DeleteRoleHandler(IRoleStore roles, RoleAccess access) : IRequestHandler<DeleteRole, Unit>
{
    public async Task<Result<Unit>> HandleAsync(DeleteRole request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await roles.FindAsync(new RoleId(request.RoleId), cancellationToken) is not { } role)
        {
            return new Error(RoleErrorCodes.Unknown, ErrorKind.NotFound, "roleId");
        }

        var reach = await access.CheckReachAsync(role.IsOwner, role.Permissions, cancellationToken);
        var deletion = reach.Succeeded ? role.CheckDeletion(request.RemoveFromPeople) : reach;

        if (deletion.Succeeded)
        {
            roles.Remove(role);
        }

        return deletion;
    }
}
