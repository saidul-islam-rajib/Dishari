using Platform.Identity.Domain.Riders;

namespace Platform.Identity.Application.Riders;

public interface IRiderStore
{
    Task LockAsync(Guid accountId, CancellationToken cancellationToken);

    Task<RiderProfile?> FindAsync(Guid accountId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Vehicle>> ListVehiclesAsync(Guid accountId, CancellationToken cancellationToken);

    Task<bool> IsVehicleKnownAsync(VehicleId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> ListDueAsync(DateTimeOffset today, bool areWorkPhotosOn, int most, CancellationToken cancellationToken);

    Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken);

    void Add(RiderProfile profile);

    void Add(Vehicle vehicle);

    void Remove(Vehicle vehicle);
}
