using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Domain;

namespace Platform.Messaging;

internal sealed class DomainEventDispatcher(IServiceProvider services)
{
    public async Task DispatchAsync(DbContext context, CancellationToken cancellationToken)
    {
        while (TakeEvents(context) is { Count: > 0 } domainEvents)
        {
            foreach (var domainEvent in domainEvents)
            {
                await HandleAsync((dynamic)domainEvent, cancellationToken);
            }
        }
    }

    private static List<IDomainEvent> TakeEvents(DbContext context)
    {
        var aggregates = context.ChangeTracker.Entries<IAggregateRoot>().Select(entry => entry.Entity).ToArray();
        var domainEvents = aggregates.SelectMany(aggregate => aggregate.DomainEvents).ToList();
        Array.ForEach(aggregates, aggregate => aggregate.ClearDomainEvents());
        return domainEvents;
    }

    private async Task HandleAsync<TEvent>(TEvent domainEvent, CancellationToken cancellationToken)
        where TEvent : IDomainEvent
    {
        foreach (var handler in services.GetServices<IDomainEventHandler<TEvent>>())
        {
            await handler.HandleAsync(domainEvent, cancellationToken);
        }
    }
}
