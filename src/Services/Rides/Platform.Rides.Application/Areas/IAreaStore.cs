using Platform.Rides.Domain.Areas;

namespace Platform.Rides.Application.Areas;

public interface IAreaStore
{
    Task<IReadOnlyList<RideArea>> ListAsync(CancellationToken cancellationToken);

    Task<RideArea?> FindAsync(RideAreaId id, CancellationToken cancellationToken);

    Task<KnownLicence?> FindLicenceAsync(string service, CancellationToken cancellationToken);

    void Add(RideArea area);

    void Add(KnownLicence licence);
}

public interface IRideKinds
{
    IReadOnlyList<RideKind> All { get; }
}
