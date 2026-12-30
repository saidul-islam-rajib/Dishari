using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Identity.Application.People;

namespace Platform.Identity.Infrastructure.People;

public sealed class LeavingConsumer(IServiceScopeFactory scopes) : IEventConsumer<AccountDeleted>
{
    public async Task HandleAsync(AccountDeleted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        await using var scope = scopes.CreateAsyncScope();
        var leaving = scope.ServiceProvider.GetRequiredService<Leaving>();
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            token => leaving.ForgetAsync(integrationEvent.AccountId, token), keepChangesOnFailure: false, cancellationToken);
    }
}
