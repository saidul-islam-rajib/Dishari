namespace Platform.Evidence.Contracts.Events;

public sealed record PicturesWanted(Guid UploadId, IReadOnlyList<PictureMoment> Pictures);

public sealed record PictureMoment(Guid Id, long AtMs);
