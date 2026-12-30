using Platform.Application;
using Platform.Domain;
using Platform.Identity.Application.Papers;
using Platform.Identity.Application.Riders;
using Platform.Identity.Application.WorkPhotos;
using Platform.Identity.Contracts.Events;

namespace Platform.Identity.Application.People;

public sealed class Leaving(IRiderStore riders, IPersonStore people, IPaperStore papers, IWorkPhotoStore photos, IEventPublisher publisher)
{
    public async Task<Result<Unit>> ForgetAsync(Guid accountId, CancellationToken cancellationToken)
    {
        await riders.LockAsync(accountId, cancellationToken);
        var rider = await riders.FindAsync(accountId, cancellationToken);
        var person = await people.FindAsync(accountId, cancellationToken);

        if (rider is { Version: > 0 })
        {
            await publisher.PublishAsync(
                new RiderProfileChanged(accountId, false, null, 0, null, null, rider.Version + 1), accountId.ToString());
        }

        if (person is { Version: > 0 })
        {
            await publisher.PublishAsync(new PersonChecked(accountId, false, null, person.Version + 1), accountId.ToString());
        }

        await photos.ForgetAccountAsync(accountId, cancellationToken);
        await papers.ForgetAccountAsync(accountId, cancellationToken);
        await riders.ForgetAccountAsync(accountId, cancellationToken);
        await people.ForgetAccountAsync(accountId, cancellationToken);
        return Unit.Value;
    }
}
