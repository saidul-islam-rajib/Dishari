namespace Platform.Vision.Contracts.Events;

public sealed record PicturesCut(Guid UploadId, string CheckedBy, IReadOnlyList<CutPicture> Pictures);

public sealed record CutPicture(Guid Id, string ContentType, long Bytes);
