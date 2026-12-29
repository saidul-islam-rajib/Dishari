using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Dangers;
using Platform.Evidence.Contracts.Events;
using Platform.Live.Application.Dangers;

namespace Platform.Live.Infrastructure.Dangers;

public sealed class HoleVisitedConsumer(IServiceScopeFactory scopes) : IEventConsumer<HoleVisited>
{
    public async Task HandleAsync(HoleVisited integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var visit = new HoleVisit(
            integrationEvent.VisitId,
            integrationEvent.HoleId,
            integrationEvent.Repaired,
            Place.Create(integrationEvent.Latitude, integrationEvent.Longitude),
            integrationEvent.AccuracyMetres,
            integrationEvent.SeenAt,
            integrationEvent.VisitedBy);
        await using var scope = scopes.CreateAsyncScope();
        var holes = scope.ServiceProvider.GetRequiredService<VisitedHoles>();
        var kept = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            token => holes.KeepAsync(visit, token), keepChangesOnFailure: false, cancellationToken);

        if (!kept.Succeeded)
        {
            throw new InvalidOperationException(
                $"Visit {visit.Id} was refused: {string.Join(", ", kept.Errors.Select(error => error.Code))}");
        }
    }
}
