using Platform.Accounts.Application.Access;
using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.Staff;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Roles;
using Platform.Accounts.Domain.Staff;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Roles;

public sealed record GiveRole(Guid RoleId, Guid AccountId, string? Reason) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.GiveRoles);

    public AuditSubject Audit => new("roles.give", $"{AccountId} {RoleId}", Reason);
}

public sealed record TakeRole(Guid RoleId, Guid AccountId, string? Reason) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.GiveRoles);

    public AuditSubject Audit => new("roles.take", $"{AccountId} {RoleId}", Reason);
}

public sealed class RoleFinder(IRoleStore roles, RoleAccess access)
{
    public async Task<Result<Role>> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await roles.FindAsync(new RoleId(id), cancellationToken) is not { } role)
        {
            return new Error(RoleErrorCodes.Unknown, ErrorKind.NotFound, "roleId");
        }

        var reach = await access.CheckReachAsync(role.IsOwner, role.Permissions, cancellationToken);
        return reach.Succeeded ? role : Result.Failure<Role>(reach.Errors);
    }
}

public sealed class GiveRoleHandler(
    IRoleStore roles,
    RoleFinder finder,
    IAccountStore accounts,
    IStaffStore staff,
    TimeProvider clock)
    : IRequestHandler<GiveRole, Unit>
{
    public async Task<Result<Unit>> HandleAsync(GiveRole request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var role = await finder.FindAsync(request.RoleId, cancellationToken);

        if (!role.Succeeded)
        {
            return Result.Failure<Unit>(role.Errors);
        }

        if (await accounts.FindAsync(new AccountId(request.AccountId), cancellationToken) is not { } account)
        {
            return new Error(AccountErrorCodes.Unknown, ErrorKind.NotFound, "accountId");
        }

        if (await roles.FindGrantAsync(role.Value.Id, account.Id, cancellationToken) is not null)
        {
            return new Error(RoleErrorCodes.AlreadyGiven, ErrorKind.Conflict);
        }

        if (await staff.FindAsync(account.Id, cancellationToken) is not { State: StaffState.Active })
        {
            return new Error(StaffErrorCodes.NotActive, ErrorKind.Conflict, "accountId");
        }

        roles.Add(role.Value.Give(account.Id, clock.GetUtcNow()));
        return Unit.Value;
    }
}

public sealed class TakeRoleHandler(IRoleStore roles, RoleFinder finder) : IRequestHandler<TakeRole, Unit>
{
    public async Task<Result<Unit>> HandleAsync(TakeRole request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var role = await finder.FindAsync(request.RoleId, cancellationToken);

        if (!role.Succeeded)
        {
            return Result.Failure<Unit>(role.Errors);
        }

        var grant = await roles.FindGrantAsync(role.Value.Id, new AccountId(request.AccountId), cancellationToken);

        if (grant is null)
        {
            return new Error(RoleErrorCodes.NotGiven, ErrorKind.NotFound);
        }

        var taken = role.Value.Take();

        if (taken.Succeeded)
        {
            roles.Remove(grant);
        }

        return taken;
    }
}
