using FluentValidation;
using Platform.Accounts.Application.Access;
using Platform.Accounts.Application.Roles;
using Platform.Accounts.Application.Sessions;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Sessions;
using Platform.Accounts.Domain.Staff;
using Platform.Application;
using Platform.Contacts;
using Platform.Domain;

namespace Platform.Accounts.Application.Staff;

public sealed record StaffView(
    Guid AccountId,
    string Name,
    string? Number,
    StaffState State,
    IReadOnlyList<Guid> Roles,
    DateTimeOffset JoinedAt,
    DateTimeOffset? LastSignedInAt) : IPersonRecord;

public sealed record ListStaff(Guid? After, int? Size) : IQuery<Page<StaffView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewStaff);
}

public sealed class ListStaffValidator : AbstractValidator<ListStaff>
{
    public ListStaffValidator() => RuleFor(request => request.Size).IsPageSize();
}

public sealed class ListStaffHandler(IStaffStore staff, IPersonalData personalData)
    : IRequestHandler<ListStaff, Page<StaffView>>
{
    public async Task<Result<Page<StaffView>>> HandleAsync(ListStaff request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        var rows = await staff.ListAsync(request.After, size + 1, cancellationToken);

        return rows.Select(row => new StaffView(
            row.Account.Id.Value,
            row.Account.Name,
            row.Account.NumberContent is { } content
                ? PhoneNumber.Create(personalData.Reveal(content)).Value.ToString()
                : null,
            row.Member.State,
            row.Roles,
            row.Member.JoinedAt,
            row.Member.LastSignedInAt)).ToPage(size);
    }
}

public sealed record InviteStaff(string? Name, string? Number, string? Reason) : ICommand<Invitation>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeStaff);

    public AuditSubject Audit => new("staff.invite", string.Empty, Reason);
}

public sealed class InviteStaffHandler(StaffAccounts people, IStaffStore staff, StaffInviter inviter)
    : IRequestHandler<InviteStaff, Invitation>
{
    public async Task<Result<Invitation>> HandleAsync(InviteStaff request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var account = await people.FindOrOpenAsync(request.Number, request.Name, cancellationToken);

        if (!account.Succeeded)
        {
            return Result.Failure<Invitation>(account.Errors);
        }

        return await staff.FindAsync(account.Value.Id, cancellationToken) is null
            ? await inviter.InviteAsync(account.Value.Id, known: null, cancellationToken)
            : new Error(StaffErrorCodes.AlreadyInvited, ErrorKind.Conflict, "number");
    }
}

public sealed record BlockStaff(Guid AccountId, string? Reason) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeStaff);

    public AuditSubject Audit => new("staff.block", AccountId.ToString(), Reason);
}

public sealed record ResetStaff(Guid AccountId, string? Reason) : ICommand<Invitation>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeStaff);

    public AuditSubject Audit => new("staff.reset", AccountId.ToString(), Reason);
}

public sealed class StaffFinder(IStaffStore staff, IRoleStore roles, RoleAccess access, ICurrentUser user)
{
    public async Task<Result<StaffMember>> FindAsync(Guid accountId, CancellationToken cancellationToken)
    {
        if (accountId == user.AccountId)
        {
            return new Error(StaffErrorCodes.IsSelf, ErrorKind.Conflict);
        }

        var id = new AccountId(accountId);

        if (await staff.FindAsync(id, cancellationToken) is not { } member)
        {
            return new Error(StaffErrorCodes.Unknown, ErrorKind.NotFound, "accountId");
        }

        var held = await roles.ListOfAsync(id, cancellationToken);
        var reach = await access.CheckReachAsync(
            held.Any(role => role.IsOwner), held.SelectMany(role => role.Permissions), cancellationToken);
        return reach.Succeeded ? member : Result.Failure<StaffMember>(reach.Errors);
    }
}

public sealed class BlockStaffHandler(
    StaffFinder finder,
    IRoleStore roles,
    ISessionStore sessions,
    SessionKeeper keeper) : IRequestHandler<BlockStaff, Unit>
{
    public async Task<Result<Unit>> HandleAsync(BlockStaff request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var member = await finder.FindAsync(request.AccountId, cancellationToken);

        if (!member.Succeeded)
        {
            return Result.Failure<Unit>(member.Errors);
        }

        var accountId = member.Value.AccountId;

        if ((await roles.ListOfAsync(accountId, cancellationToken)).Any(role => role.IsOwner))
        {
            return new Error(StaffErrorCodes.IsOwner, ErrorKind.Conflict);
        }

        member.Value.Block();
        keeper.End(await sessions.ListOpenAsync(accountId, cancellationToken), SessionEnd.Blocked);
        return Unit.Value;
    }
}

public sealed class ResetStaffHandler(
    StaffFinder finder,
    StaffInviter inviter,
    ISessionStore sessions,
    SessionKeeper keeper) : IRequestHandler<ResetStaff, Invitation>
{
    public async Task<Result<Invitation>> HandleAsync(ResetStaff request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var member = await finder.FindAsync(request.AccountId, cancellationToken);

        if (!member.Succeeded)
        {
            return Result.Failure<Invitation>(member.Errors);
        }

        var accountId = member.Value.AccountId;
        keeper.End(await sessions.ListOpenAsync(accountId, cancellationToken), SessionEnd.Blocked);
        return await inviter.InviteAsync(accountId, member.Value, cancellationToken);
    }
}
