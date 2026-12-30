using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.Riders;

namespace Platform.Identity.Application.Checks;

public sealed record WaitingAccount(Guid AccountId, int Papers, DateTimeOffset Since);

public interface ICheckStore
{
    Task<IReadOnlyList<WaitingAccount>> ListWaitingAsync(int most, CancellationToken cancellationToken);

    Task<IReadOnlyList<RiderProfile>> ListRidersAsync(
        IReadOnlyCollection<Guid> accounts, CancellationToken cancellationToken);

    Task<IReadOnlyList<RiderProfile>> ListRidersAsync(RiderFilter filter, int most, CancellationToken cancellationToken);

    Task<IReadOnlyList<Vehicle>> ListVehiclesAsync(IReadOnlyCollection<Guid> accounts, CancellationToken cancellationToken);

    Task<int> CountSameNumberAsync(Paper paper, CancellationToken cancellationToken);

    Task<int> CountSamePlateAsync(Vehicle vehicle, CancellationToken cancellationToken);
}
