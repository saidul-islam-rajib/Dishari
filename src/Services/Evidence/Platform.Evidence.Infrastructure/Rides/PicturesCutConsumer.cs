using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Evidence.Application.Rides;
using Platform.Evidence.Application.Training;
using Platform.Vision.Contracts.Events;

namespace Platform.Evidence.Infrastructure.Rides;

public sealed class PicturesCutConsumer(IServiceScopeFactory scopes) : IEventConsumer<PicturesCut>
{
    public async Task HandleAsync(PicturesCut integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        KeptPicture[] pictures =
            [.. integrationEvent.Pictures.Select(picture => new KeptPicture(picture.Id, picture.ContentType, picture.Bytes))];

        foreach (var hole in await UseAsync((FoundHoles found) => found.ListAsync(integrationEvent.UploadId, cancellationToken)))
        {
            var added = await UseAsync((FoundHoles found) => found.AddAsync(
                integrationEvent.UploadId, hole, pictures, integrationEvent.CheckedBy, cancellationToken));

            if (!added.Succeeded)
            {
                throw new InvalidOperationException($"The hole {hole} changed meanwhile.");
            }
        }

        var lessons = await UseAsync((RideLessons found) => found.ListAsync(integrationEvent.UploadId, cancellationToken));

        foreach (var picture in pictures.IntersectBy(lessons, picture => picture.Id))
        {
            var added = await UseAsync((RideLessons found) => found.AddAsync(
                integrationEvent.UploadId, picture, integrationEvent.CheckedBy, cancellationToken));

            if (!added.Succeeded)
            {
                throw new InvalidOperationException($"The picture {picture.Id} changed meanwhile.");
            }
        }
    }

    private async Task<T> UseAsync<TPart, T>(Func<TPart, Task<T>> work)
        where TPart : notnull
    {
        await using var scope = scopes.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<TPart>());
    }
}
