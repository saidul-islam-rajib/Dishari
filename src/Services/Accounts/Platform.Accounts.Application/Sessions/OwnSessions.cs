using Platform.Accounts.Application.QuickKeys;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Sessions;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Sessions;

public sealed record SessionView(Guid Id, DateTimeOffset StartedAt, DateTimeOffset LastUsedAt, bool IsCurrent);

public sealed record ListOwnSessions : IQuery<IReadOnlyList<SessionView>>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ListOwnSessionsHandler(ISessionStore sessions, ICurrentUser user)
    : IRequestHandler<ListOwnSessions, IReadOnlyList<SessionView>>
{
    public async Task<Result<IReadOnlyList<SessionView>>> HandleAsync(
        ListOwnSessions request,
        CancellationToken cancellationToken)
    {
        var open = await sessions.ListOpenAsync(new AccountId(user.AccountId!.Value), cancellationToken);

        return Result.Success<IReadOnlyList<SessionView>>(
        [
            .. open.Select(session => new SessionView(
                session.Id.Value, session.StartedAt, session.LastUsedAt, session.Id.Value == user.SessionId)),
        ]);
    }
}

public sealed record SignOut(Guid? SessionId) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class SignOutHandler(ISessionStore sessions, SessionKeeper keeper, ICurrentUser user)
    : IRequestHandler<SignOut, Unit>
{
    public async Task<Result<Unit>> HandleAsync(SignOut request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var wanted = request.SessionId ?? user.SessionId ?? Guid.Empty;
        var session = await sessions.FindAsync(new SessionId(wanted), cancellationToken);

        if (session is null || session.AccountId.Value != user.AccountId)
        {
            return new Error(SessionErrorCodes.Unknown, ErrorKind.NotFound, "sessionId");
        }

        keeper.End([session], SessionEnd.SignedOut);
        return Unit.Value;
    }
}

public sealed record SignOutEverywhere(bool KeepThisPhone) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class SignOutEverywhereHandler(
    ISessionStore sessions,
    SessionKeeper keeper,
    IQuickKeyStore quickKeys,
    ICurrentUser user)
    : IRequestHandler<SignOutEverywhere, Unit>
{
    public async Task<Result<Unit>> HandleAsync(SignOutEverywhere request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var accountId = new AccountId(user.AccountId!.Value);
        var open = await sessions.ListOpenAsync(accountId, cancellationToken);
        var kept = open.FirstOrDefault(session => request.KeepThisPhone && session.Id.Value == user.SessionId);
        await quickKeys.RemoveAsync(accountId, kept?.PhoneId, cancellationToken);
        keeper.End(
            open.Where(session => !request.KeepThisPhone || session.Id.Value != user.SessionId),
            SessionEnd.SignedOut);
        return Unit.Value;
    }
}
