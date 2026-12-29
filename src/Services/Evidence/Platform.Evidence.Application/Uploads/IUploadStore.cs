using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Uploads;

public interface IUploadStore
{
    Task<Upload?> FindAsync(UploadId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<UploadPart>> ListPartsAsync(UploadId id, CancellationToken cancellationToken);

    Task<UploadPart?> FindPartAsync(UploadId id, int number, CancellationToken cancellationToken);

    Task WaitForTurnAsync(string name, CancellationToken cancellationToken);

    Task<IReadOnlyList<DateTimeOffset>> ListStartsAsync(
        Guid ownerId, IReadOnlyCollection<FileKind> kinds, DateTimeOffset since, CancellationToken cancellationToken);

    Task<bool> WasSentAsync(Upload upload, CancellationToken cancellationToken);

    Task<IReadOnlyList<Upload>> ListOfAsync(Guid ownerId, Guid? after, int size, CancellationToken cancellationToken);

    Task ForgetOwnerAsync(Guid ownerId, CancellationToken cancellationToken);

    void Add(Upload upload);

    void Add(UploadPart part);
}

public interface IUploadKinds
{
    FileKind? Find(string? contentType);
}
