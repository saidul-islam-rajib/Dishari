using Microsoft.Extensions.Hosting;
using Wolverine.Runtime;

namespace Platform.Messaging;

internal sealed record ConsumedEvents(IReadOnlyList<Type> Types);

internal sealed class ConsumerCheck(IWolverineRuntime runtime, ConsumedEvents events) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        foreach (var type in events.Types)
        {
            ((WolverineRuntime)runtime).Handlers.HandlerFor(type);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
