using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.WorkPhotos;

namespace Platform.Identity.Application.WorkPhotos;

public interface IWorkPhotoStore
{
    Task<WorkPhoto?> FindAsync(Guid accountId, CancellationToken cancellationToken);

    Task<IReadOnlyList<WorkPhoto>> ListWaitingAsync(int most, CancellationToken cancellationToken);

    Task RemovePictureAsync(PaperPictureId id, CancellationToken cancellationToken);

    Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken);

    void Add(WorkPhoto photo);

    void Remove(WorkPhoto photo);
}
