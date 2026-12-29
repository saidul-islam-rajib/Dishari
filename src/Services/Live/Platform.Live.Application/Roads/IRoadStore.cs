using Platform.Live.Domain.Roads;

namespace Platform.Live.Application.Roads;

public interface IRoadStore
{
    Task<IReadOnlyList<RoadLine>> ListAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<RoadLine>> ListToChangeAsync(CancellationToken cancellationToken);

    Task<RoadLine?> FindAsync(RoadLineId id, CancellationToken cancellationToken);

    Task<RoadRide?> FindRideAsync(RoadRideId id, CancellationToken cancellationToken);

    Task<LaneScore> SumLanesAsync(CancellationToken cancellationToken);

    void Add(RoadLine line);

    void Add(RoadRide ride);

    void Remove(RoadLine line);
}
