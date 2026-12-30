using System.Collections.Concurrent;
using Platform.Application;

namespace Platform.Identity.Tests.Running;

public sealed class HeardEvents : IEventPublisher
{
    private readonly ConcurrentQueue<(object Event, string Key)> _all = new();

    public IReadOnlyList<T> Of<T>() => [.. _all.Select(heard => heard.Event).OfType<T>()];

    public IReadOnlyList<string> KeysOf<T>() => [.. _all.Where(heard => heard.Event is T).Select(heard => heard.Key)];

    public Task PublishAsync<TEvent>(TEvent integrationEvent, string orderingKey)
        where TEvent : class
    {
        _all.Enqueue((integrationEvent, orderingKey));
        return Task.CompletedTask;
    }
}
