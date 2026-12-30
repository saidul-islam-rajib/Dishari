using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Orders.Contracts.Events;
using Platform.Payments.Application.Earnings;

namespace Platform.Payments.Infrastructure.Orders;

public sealed class OrderFinishedConsumer(IServiceScopeFactory scopes) : IEventConsumer<OrderFinished>
{
    public Task HandleAsync(OrderFinished integrationEvent, CancellationToken cancellationToken) =>
        scopes.SaveAsync<OrderDesk>((desk, token) => desk.FinishAsync(integrationEvent, token), cancellationToken);
}

public sealed class OrderClearedConsumer(IServiceScopeFactory scopes) : IEventConsumer<OrderCleared>
{
    public Task HandleAsync(OrderCleared integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return scopes.SaveAsync<OrderDesk>(
            (desk, token) => desk.DecideAsync(integrationEvent.Kind, integrationEvent.OrderId, isReal: true, token),
            cancellationToken);
    }
}

public sealed class OrderRefusedConsumer(IServiceScopeFactory scopes) : IEventConsumer<OrderRefused>
{
    public Task HandleAsync(OrderRefused integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return scopes.SaveAsync<OrderDesk>(
            (desk, token) => desk.DecideAsync(integrationEvent.Kind, integrationEvent.OrderId, isReal: false, token),
            cancellationToken);
    }
}

public sealed class RewardGivenConsumer(IServiceScopeFactory scopes) : IEventConsumer<RewardGiven>
{
    public Task HandleAsync(RewardGiven integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return scopes.SaveAsync<RewardDesk>(
            (desk, token) => desk.GiveAsync(integrationEvent.RewardId, integrationEvent.EarnerId, integrationEvent.Paisa, token),
            cancellationToken);
    }
}

public sealed class EarnerFinedConsumer(IServiceScopeFactory scopes) : IEventConsumer<EarnerFined>
{
    public Task HandleAsync(EarnerFined integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return scopes.SaveAsync<FineDesk>(
            (desk, token) => desk.GiveAsync(
                integrationEvent.FineId, integrationEvent.EarnerId, integrationEvent.Paisa, integrationEvent.GivenAt, token),
            cancellationToken);
    }
}

public sealed class EarnerFineRemovedConsumer(IServiceScopeFactory scopes) : IEventConsumer<EarnerFineRemoved>
{
    public Task HandleAsync(EarnerFineRemoved integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return scopes.SaveAsync<FineDesk>(
            (desk, token) => desk.RemoveAsync(integrationEvent.FineId, integrationEvent.EarnerId, token), cancellationToken);
    }
}
