using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Payments.Application.Cards;
using Platform.Payments.Infrastructure.Orders;

namespace Platform.Payments.Infrastructure.Leaving;

public sealed class LeavingConsumer(IServiceScopeFactory scopes) : IEventConsumer<AccountDeleted>
{
    public Task HandleAsync(AccountDeleted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return scopes.SaveAsync<CardDesk>(
            (desk, token) => desk.RemoveAllAsync(integrationEvent.AccountId, token), cancellationToken);
    }
}
