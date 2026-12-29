using Platform.Accounts.Domain.Sessions;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Sessions;

public sealed record ContinueSession(Guid SessionId) : ICommand<OpenSession>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class ContinueSessionHandler(ISessionStore sessions, TimeProvider clock)
    : IRequestHandler<ContinueSession, OpenSession>
{
    public async Task<Result<OpenSession>> HandleAsync(ContinueSession request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var session = await sessions.FindAsync(new SessionId(request.SessionId), cancellationToken);
        var used = session?.Use(clock.GetUtcNow())
            ?? new Error(SessionErrorCodes.Ended, ErrorKind.Unauthenticated);

        return used.Succeeded
            ? new OpenSession(session!.Id.Value, session.AccountId.Value, session.TwoSteps)
            : Result.Failure<OpenSession>(used.Errors);
    }
}

public sealed record CloseMisusedSession(Guid SessionId) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class CloseMisusedSessionHandler(ISessionStore sessions, SessionKeeper keeper)
    : IRequestHandler<CloseMisusedSession, Unit>
{
    public async Task<Result<Unit>> HandleAsync(CloseMisusedSession request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await sessions.FindAsync(new SessionId(request.SessionId), cancellationToken) is { } session)
        {
            keeper.End([session], SessionEnd.TokenMisused);
        }

        return Unit.Value;
    }
}
