using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Domain;
using Platform.Orders.Contracts.Events;
using Platform.Payments.Application.Charges;

namespace Platform.Payments.Infrastructure.Orders;

internal static class Consuming
{
    public static async Task SaveAsync<TDesk>(
        this IServiceScopeFactory scopes, Func<TDesk, CancellationToken, Task> change, CancellationToken cancellationToken)
        where TDesk : notnull
    {
        await using var scope = scopes.CreateAsyncScope();
        var desk = scope.ServiceProvider.GetRequiredService<TDesk>();
        var saved = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            async token =>
            {
                await change(desk, token);
                return Result.Success(Unit.Value);
            },
            keepChangesOnFailure: false,
            cancellationToken);

        if (!saved.Succeeded)
        {
            throw new InvalidOperationException(saved.Errors[0].Code);
        }
    }
}

public sealed class ChargeWantedConsumer(IServiceScopeFactory scopes) : IEventConsumer<ChargeWanted>
{
    public Task HandleAsync(ChargeWanted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return scopes.SaveAsync<ChargeOpener>(
            (opener, token) => opener.OpenAsync(
                integrationEvent.Kind,
                integrationEvent.OrderId,
                integrationEvent.PayerId,
                integrationEvent.Paisa,
                integrationEvent.LastMoment,
                token),
            cancellationToken);
    }
}

public sealed class ChargeWithdrawnConsumer(IServiceScopeFactory scopes) : IEventConsumer<ChargeWithdrawn>
{
    public Task HandleAsync(ChargeWithdrawn integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return scopes.SaveAsync<ChargeDesk>(
            (desk, token) => desk.WithdrawAsync(
                integrationEvent.Kind, integrationEvent.OrderId, integrationEvent.PayerId, token),
            cancellationToken);
    }
}
