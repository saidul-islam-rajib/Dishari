using Microsoft.EntityFrameworkCore;
using Platform.Application;
using Wolverine;
using Wolverine.EntityFrameworkCore;

namespace Platform.Messaging;

internal sealed class OutboxEventPublisher<TContext>(IDbContextOutbox<TContext> outbox) : IEventPublisher
    where TContext : DbContext
{
    public async Task PublishAsync<TEvent>(TEvent integrationEvent, string orderingKey)
        where TEvent : class =>
        await outbox.PublishAsync(integrationEvent, new DeliveryOptions { PartitionKey = orderingKey });
}
