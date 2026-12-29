namespace Platform.Vision.Contracts.Events;

public sealed record FileLocked(Guid UploadId, double Score, string CheckedBy);
