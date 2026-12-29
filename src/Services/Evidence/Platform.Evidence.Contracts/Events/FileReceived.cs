namespace Platform.Evidence.Contracts.Events;

public sealed record FileReceived(Guid UploadId, string Kind, string ContentType);
