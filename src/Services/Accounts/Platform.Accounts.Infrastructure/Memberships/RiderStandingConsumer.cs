using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Application.Memberships;
using Platform.Application;
using Platform.Identity.Contracts.Events;

namespace Platform.Accounts.Infrastructure.Memberships;

public sealed class RiderStandingConsumer(IServiceScopeFactory scopes) : IEventConsumer<RiderProfileChanged>
{
    private const string RiderType = "rider";

    public async Task HandleAsync(RiderProfileChanged integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        await using var scope = scopes.CreateAsyncScope();
        var follower = scope.ServiceProvider.GetRequiredService<FollowedMemberships>();
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            token => follower.FollowAsync(integrationEvent.AccountId, RiderType, integrationEvent.MayRide, token),
            keepChangesOnFailure: false,
            cancellationToken);
    }
}
