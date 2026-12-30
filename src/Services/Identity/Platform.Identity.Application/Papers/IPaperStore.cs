using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.Riders;

namespace Platform.Identity.Application.Papers;

public interface IPaperStore
{
    Task<IReadOnlyList<Paper>> ListAsync(Guid accountId, CancellationToken cancellationToken);

    Task<Paper?> FindAsync(PaperId id, CancellationToken cancellationToken);

    Task<bool> IsAcceptedElsewhereAsync(
        string kind, byte[] numberIndex, Guid accountId, CancellationToken cancellationToken);

    Task<PaperPicture?> FindPictureAsync(PaperPictureId id, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, Guid>> ListAcceptedPicturesAsync(
        string kind, IReadOnlyCollection<Guid> accounts, CancellationToken cancellationToken);

    Task<int> CountPicturesAsync(Guid accountId, DateTimeOffset since, CancellationToken cancellationToken);

    Task RemoveOfVehicleAsync(VehicleId vehicle, CancellationToken cancellationToken);

    Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken);

    void Add(Paper paper);

    void Add(PaperPicture picture);
}
