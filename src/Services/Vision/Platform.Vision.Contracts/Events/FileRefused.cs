namespace Platform.Vision.Contracts.Events;

public sealed record FileRefused(Guid UploadId, string Reason, string CheckedBy);
