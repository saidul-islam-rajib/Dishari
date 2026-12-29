namespace Platform.Vision.Contracts.Events;

public sealed record FileChecked(Guid UploadId, string ContentType, long Bytes, string CheckedBy);
