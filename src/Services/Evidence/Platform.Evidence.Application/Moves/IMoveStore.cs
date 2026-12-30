using Platform.Evidence.Application.Reports;
using Platform.Evidence.Domain.Moves;

namespace Platform.Evidence.Application.Moves;

public interface IMoveStore
{
    Task<bool> IsKnownAsync(SuddenMoveId id, CancellationToken cancellationToken);

    Task<int> CountAsync(Guid riderId, DateTimeOffset since, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> ListRidersAsync(SuddenPlaceId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<SuddenPlace>> ListPlacesAsync(PlaceBox box, DateTimeOffset closedAfter, CancellationToken cancellationToken);

    Task<SuddenPlace?> FindPlaceAsync(SuddenPlaceId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<SuddenPlace>> ListWaitingAsync(Guid? after, int size, CancellationToken cancellationToken);

    Task ForgetAsync(Guid riderId, CancellationToken cancellationToken);

    Task ForgetBeforeAsync(DateTimeOffset sentAt, CancellationToken cancellationToken);

    void Add(SuddenMove move);

    void Add(SuddenPlace place);
}
