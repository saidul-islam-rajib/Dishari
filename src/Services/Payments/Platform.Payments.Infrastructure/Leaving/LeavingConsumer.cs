using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Payments.Application.Leaving;
using Platform.Payments.Infrastructure.Orders;

namespace Platform.Payments.Infrastructure.Leaving;

public sealed class LeavingConsumer(IServiceScopeFactory scopes) : IEventConsumer<AccountDeleted>
{
    public Task HandleAsync(AccountDeleted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return scopes.SaveAsync<LeavingDesk>(
            (desk, token) => desk.CloseAsync(integrationEvent.AccountId, token), cancellationToken);
    }
}
