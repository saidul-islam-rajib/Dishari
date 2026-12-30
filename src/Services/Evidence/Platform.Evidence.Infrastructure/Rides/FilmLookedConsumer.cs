using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Evidence.Application.Rides;
using Platform.Evidence.Domain.Finds;
using Platform.Vision.Contracts.Events;

namespace Platform.Evidence.Infrastructure.Rides;

public sealed class FilmLookedConsumer(IServiceScopeFactory scopes) : IEventConsumer<FilmLooked>
{
    public async Task HandleAsync(FilmLooked integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var film = new SeenFilm(
            integrationEvent.Width, integrationEvent.Height, [.. integrationEvent.Looks.Select(ToLook)]);
        await using var scope = scopes.CreateAsyncScope();
        var kept = await scope.ServiceProvider.GetRequiredService<FilmFinds>()
            .KeepAsync(integrationEvent.UploadId, integrationEvent.Model, film, cancellationToken);

        if (!kept.Succeeded)
        {
            throw new InvalidOperationException($"The ride of the film {integrationEvent.UploadId} changed meanwhile.");
        }
    }

    private static SeenLook ToLook(FilmLook look) => new(look.AtMs, [.. look.Finds.Select(find =>
        new SeenFind(find.Type, find.Certainty, new SeenBox(find.Left, find.Top, find.Width, find.Height)))]);
}
