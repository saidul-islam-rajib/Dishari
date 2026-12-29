using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Contracts.Events;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Uploads;

public sealed class AskForCheck(IEventPublisher publisher) : IDomainEventHandler<UploadReceived>
{
    public Task HandleAsync(UploadReceived domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var upload = domainEvent.UploadId.Value;
        return publisher.PublishAsync(
            new FileReceived(upload, domainEvent.Plan.Kind.ToString(), domainEvent.Plan.ContentType), upload.ToString());
    }
}

public interface ICheckResults
{
    Task KeepAsync(Guid uploadId, Action<Upload> change, CancellationToken cancellationToken);
}
