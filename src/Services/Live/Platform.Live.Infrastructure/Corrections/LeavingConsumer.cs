using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Live.Application.Corrections;

namespace Platform.Live.Infrastructure.Corrections;

public sealed class LeavingConsumer(IServiceScopeFactory scopes) : IEventConsumer<AccountDeleted>
{
    public async Task HandleAsync(AccountDeleted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ICorrectionStore>()
            .ForgetAsync(integrationEvent.AccountId, cancellationToken);
    }
}
