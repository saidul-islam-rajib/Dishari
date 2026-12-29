using Platform.Evidence.Domain.Rides;

namespace Platform.Evidence.Application.Rides;

public interface IRideStore
{
    Task WaitForTurnAsync(Guid collectorId, CancellationToken cancellationToken);

    Task<Ride?> FindAsync(RideId id, CancellationToken cancellationToken);

    Task<Ride?> FindOfVideoAsync(Guid collectorId, Guid videoId, CancellationToken cancellationToken);

    Task<IReadOnlyList<RideView>> ListOfAsync(Guid collectorId, Guid? after, int size, CancellationToken cancellationToken);

    Task ForgetAsync(Guid collectorId, CancellationToken cancellationToken);

    Task ForgetBeforeAsync(DateTimeOffset sentAt, CancellationToken cancellationToken);

    void Add(Ride ride);
}
