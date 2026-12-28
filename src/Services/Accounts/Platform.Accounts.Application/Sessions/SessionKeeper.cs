using Platform.Accounts.Contracts.Events;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Phones;
using Platform.Accounts.Domain.Sessions;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Sessions;

public sealed record OpenSession(Guid SessionId, Guid AccountId, bool TwoSteps);

public interface ISessionStore
{
    Task<Session?> FindAsync(SessionId id, CancellationToken cancellationToken);

    Task<bool> IsOpenAsync(SessionId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Session>> ListOpenAsync(AccountId accountId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Session>> ListOpenAsync(PhoneId phoneId, CancellationToken cancellationToken);

    Task<bool> WasUsedAsync(AccountId accountId, PhoneId phoneId, CancellationToken cancellationToken);

    void Add(Session session);
}

public sealed class SessionKeeper(ISessionStore sessions, IIdentifierSource identifiers, TimeProvider clock)
{
    public async Task<OpenSession> StartAsync(
        AccountId accountId,
        PhoneId? phoneId,
        bool twoSteps,
        CancellationToken cancellationToken)
    {
        if (phoneId is { } phone)
        {
            End(await sessions.ListOpenAsync(phone, cancellationToken), SessionEnd.SignedInAgain);
        }

        var session = Session.Start(new SessionId(identifiers.Next()), accountId, phoneId, twoSteps, clock.GetUtcNow());
        sessions.Add(session);
        return new OpenSession(session.Id.Value, accountId.Value, twoSteps);
    }

    public void End(IEnumerable<Session> ended, SessionEnd reason)
    {
        ArgumentNullException.ThrowIfNull(ended);

        foreach (var session in ended)
        {
            session.End(reason, identifiers.Next(), clock.GetUtcNow());
        }
    }
}

public sealed class AnnounceClosedSession(IEventPublisher publisher) : IDomainEventHandler<SessionEnded>
{
    public Task HandleAsync(SessionEnded domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return publisher.PublishAsync(
            new SessionClosed(domainEvent.SessionId.Value, domainEvent.AccountId.Value, domainEvent.OccurredAt),
            domainEvent.AccountId.Value.ToString());
    }
}
