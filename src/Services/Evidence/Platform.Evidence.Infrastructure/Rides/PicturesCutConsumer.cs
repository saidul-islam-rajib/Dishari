using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Evidence.Application.Rides;
using Platform.Vision.Contracts.Events;

namespace Platform.Evidence.Infrastructure.Rides;

public sealed class PicturesCutConsumer(IServiceScopeFactory scopes) : IEventConsumer<PicturesCut>
{
    public async Task HandleAsync(PicturesCut integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        KeptPicture[] pictures =
            [.. integrationEvent.Pictures.Select(picture => new KeptPicture(picture.Id, picture.ContentType, picture.Bytes))];

        foreach (var bump in await UseAsync(found => found.ListAsync(integrationEvent.UploadId, cancellationToken)))
        {
            var added = await UseAsync(found => found.AddAsync(
                integrationEvent.UploadId, bump, pictures, integrationEvent.CheckedBy, cancellationToken));

            if (!added.Succeeded)
            {
                throw new InvalidOperationException($"The bump {bump} changed meanwhile.");
            }
        }
    }

    private async Task<T> UseAsync<T>(Func<FoundBumps, Task<T>> work)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<FoundBumps>());
    }
}
