using Platform.Accounts.Application.Agreements;
using Platform.Accounts.Application.Sessions;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Memberships;
using Platform.Accounts.Domain.Sessions;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Memberships;

public sealed record OwnType(string Key, bool Allowed, bool Current, MembershipState? State, string? Reason);

public sealed record ReadOwnTypes : IQuery<IReadOnlyList<OwnType>>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class OwnTypeReader(
    OpenTypes types,
    IMembershipStore memberships,
    ISessionStore sessions,
    ICurrentUser user)
{
    public async Task<IReadOnlyList<OwnType>> ReadAsync(CancellationToken cancellationToken)
    {
        var open = await types.ListAsync(cancellationToken);
        var held = await memberships.ListAsync(new AccountId(user.AccountId!.Value), cancellationToken);
        var session = user.SessionId is { } id ? await sessions.FindAsync(new SessionId(id), cancellationToken) : null;
        var current = types.Read(session, open, held);

        return
        [
            .. from type in open
               let membership = held.SingleOrDefault(membership => membership.Type == type.Key)
               select new OwnType(
                   type.Key,
                   OpenTypes.IsAllowed(type, held),
                   type.Key == current,
                   membership?.State,
                   membership?.Reason),
        ];
    }
}

public sealed class ReadOwnTypesHandler(OwnTypeReader reader) : IRequestHandler<ReadOwnTypes, IReadOnlyList<OwnType>>
{
    public async Task<Result<IReadOnlyList<OwnType>>> HandleAsync(ReadOwnTypes request, CancellationToken cancellationToken) =>
        Result.Success(await reader.ReadAsync(cancellationToken));
}

public sealed record AskForType(string? Type) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class AskForTypeHandler(
    OpenTypes types,
    AgreementCheck agreements,
    IMembershipStore memberships,
    ICurrentUser user,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<AskForType, Unit>
{
    public async Task<Result<Unit>> HandleAsync(AskForType request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var type = await types.FindAsync(request.Type, cancellationToken);

        if (!type.Succeeded)
        {
            return Result.Failure<Unit>(type.Errors);
        }

        if (!type.Value.NeedsApproval)
        {
            return new Error(MembershipErrorCodes.AlreadyAsked, ErrorKind.Conflict, "type");
        }

        var accountId = new AccountId(user.AccountId!.Value);
        var agreed = await agreements.CheckAsync(accountId, type.Value.Key, cancellationToken);

        if (!agreed.Succeeded)
        {
            return agreed;
        }

        if (types.CheckDecision(type.Value.Key) is { Succeeded: false } elsewhere)
        {
            return Result.Failure<Unit>(elsewhere.Errors);
        }

        if (await memberships.FindAsync(accountId, type.Value.Key, cancellationToken) is { } known)
        {
            return known.AskAgain(clock.GetUtcNow());
        }

        memberships.Add(Membership.Ask(
            new MembershipId(identifiers.Next()), accountId, type.Value.Key, clock.GetUtcNow()));
        return Unit.Value;
    }
}

public sealed record SwitchType(string? Type) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class SwitchTypeHandler(
    OpenTypes types,
    AgreementCheck agreements,
    IMembershipStore memberships,
    ISessionStore sessions,
    ICurrentUser user) : IRequestHandler<SwitchType, Unit>
{
    public async Task<Result<Unit>> HandleAsync(SwitchType request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var type = await types.FindAsync(request.Type, cancellationToken);

        if (!type.Succeeded)
        {
            return Result.Failure<Unit>(type.Errors);
        }

        var accountId = new AccountId(user.AccountId!.Value);
        var held = await memberships.ListAsync(accountId, cancellationToken);

        if (!OpenTypes.IsAllowed(type.Value, held))
        {
            return new Error(MembershipErrorCodes.NotApproved, ErrorKind.Forbidden, "type");
        }

        var agreed = await agreements.CheckAsync(accountId, type.Value.Key, cancellationToken);

        if (!agreed.Succeeded)
        {
            return agreed;
        }

        var session = await sessions.FindAsync(new SessionId(user.SessionId!.Value), cancellationToken);
        session!.ActAs(type.Value.Key);
        return Unit.Value;
    }
}
