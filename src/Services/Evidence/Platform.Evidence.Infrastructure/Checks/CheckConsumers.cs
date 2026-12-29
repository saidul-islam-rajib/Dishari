using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Rides;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Application.Visits;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Vision.Contracts.Events;

namespace Platform.Evidence.Infrastructure.Checks;

public sealed class CheckResults(EvidenceContext context, IUploadStore uploads) : ICheckResults
{
    public async Task KeepAsync(Guid uploadId, Action<Upload> change, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(change);

        if (await uploads.FindAsync(new UploadId(uploadId), cancellationToken) is { } upload)
        {
            change(upload);
            await context.SaveChangesAsync(cancellationToken);
        }
    }
}

public sealed class CheckedFileConsumer(ICheckResults results, IServiceScopeFactory scopes) : IEventConsumer<FileChecked>
{
    public async Task HandleAsync(FileChecked integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        await results.KeepAsync(
            integrationEvent.UploadId,
            upload => upload.Accept(new CheckedCopy(integrationEvent.ContentType, integrationEvent.Bytes, integrationEvent.CheckedBy)),
            cancellationToken);
        await using var scope = scopes.CreateAsyncScope();
        var kept = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().ExecuteAsync<Unit>(
            async token =>
            {
                await scope.ServiceProvider.GetRequiredService<RideVideos>().AskAsync(integrationEvent.UploadId, token);
                await scope.ServiceProvider.GetRequiredService<VisitProofs>().TryAsync(integrationEvent.UploadId, token);
                return Unit.Value;
            },
            keepChangesOnFailure: false,
            cancellationToken);

        if (!kept.Succeeded)
        {
            throw new InvalidOperationException($"The work on file {integrationEvent.UploadId} changed meanwhile.");
        }
    }
}

public sealed class RefusedFileConsumer(ICheckResults results) : IEventConsumer<FileRefused>
{
    public Task HandleAsync(FileRefused integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return results.KeepAsync(
            integrationEvent.UploadId,
            upload => upload.Refuse(integrationEvent.Reason, integrationEvent.CheckedBy),
            cancellationToken);
    }
}

public sealed class LockedFileConsumer(ICheckResults results, TimeProvider clock) : IEventConsumer<FileLocked>
{
    public Task HandleAsync(FileLocked integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return results.KeepAsync(
            integrationEvent.UploadId,
            upload => upload.Lock(integrationEvent.Score, integrationEvent.CheckedBy, clock.GetUtcNow()),
            cancellationToken);
    }
}
