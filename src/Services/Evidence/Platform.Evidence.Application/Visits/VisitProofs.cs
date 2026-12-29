using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Reviews;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Contracts.Events;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Domain.Visits;

namespace Platform.Evidence.Application.Visits;

public sealed class VisitProofs(
    IVisitStore visits, IUploadStore uploads, HoleProof proof, IIdentifierSource identifiers, TimeProvider clock)
{
    public async Task TryAsync(Guid fileId, CancellationToken cancellationToken)
    {
        if (await uploads.FindAsync(new UploadId(fileId), cancellationToken) is not { Plan.Kind: FileKind.Picture, OwnerId: { } owner })
        {
            return;
        }

        await visits.WaitForTurnAsync(owner, cancellationToken);

        if (await visits.FindOfFileAsync(owner, fileId, cancellationToken) is { } visit)
        {
            await TryAsync(visit, cancellationToken);
        }
    }

    public async Task TryAsync(Visit visit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(visit);

        if (await uploads.FindAsync(new UploadId(visit.FileId), cancellationToken)
            is { Plan.Kind: FileKind.Picture, State: UploadState.Checked, VideoId: null } file && file.OwnerId == visit.VisitorId)
        {
            visit.Prove(identifiers.Next(), clock.GetUtcNow());
            await proof.ProveAsync(file, visit.HoleId, cancellationToken);
        }
    }
}

public sealed class TellAboutVisit(IEventPublisher publisher) : IDomainEventHandler<VisitProven>
{
    public Task HandleAsync(VisitProven domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var sight = domainEvent.Sight;
        return publisher.PublishAsync(
            new HoleVisited(
                domainEvent.VisitId.Value,
                sight.HoleId,
                sight.Result == VisitResult.Repaired,
                sight.Place.Latitude,
                sight.Place.Longitude,
                sight.AccuracyMetres,
                sight.SeenAt,
                domainEvent.VisitorId),
            sight.HoleId.ToString());
    }
}
