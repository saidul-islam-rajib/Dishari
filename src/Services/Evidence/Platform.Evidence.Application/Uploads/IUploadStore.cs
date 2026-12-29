using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Uploads;

public interface IUploadStore
{
    Task<Upload?> FindAsync(UploadId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<UploadPart>> ListPartsAsync(UploadId id, CancellationToken cancellationToken);

    Task<UploadPart?> FindPartAsync(UploadId id, int number, CancellationToken cancellationToken);

    void Add(Upload upload);

    void Add(UploadPart part);
}

public interface IUploadKinds
{
    FileKind? Find(string? contentType);
}
