using Platform.AccountsDecisions.Contracts.Events;
using Platform.Application;

namespace Platform.Access;

public sealed class StaffRightsConsumer(IKnownRights rights) : IEventConsumer<StaffRightsChanged>
{
    public Task HandleAsync(StaffRightsChanged integrationEvent, CancellationToken cancellationToken) =>
        rights.KeepAsync(integrationEvent, cancellationToken);
}

public sealed class ClosedSessionConsumer(IKnownRights rights) : IEventConsumer<SessionClosed>
{
    public Task HandleAsync(SessionClosed integrationEvent, CancellationToken cancellationToken) =>
        rights.KeepAsync(integrationEvent, cancellationToken);
}
