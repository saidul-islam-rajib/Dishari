using Platform.Rides.Domain.Fines;

namespace Platform.Rides.Application.Fines;

public interface IFineStore
{
    Task LockAsync(Guid id, CancellationToken cancellationToken);

    Task<Fine?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Fine>> ListAsync(Guid accountId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Fine>> ListCarriedAsync(Guid tripId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Fine>> ListQuestionedAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<FineCredit>> ListCreditsAsync(Guid accountId, CancellationToken cancellationToken);

    Task<IReadOnlyList<FineCredit>> ListCarriedCreditsAsync(Guid tripId, CancellationToken cancellationToken);

    Task<FineCredit?> FindWaitingAsync(Guid fineId, CancellationToken cancellationToken);

    Task<CancelRecord?> FindRecordAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<CancelRecord>> ListRecordsToLookAtAsync(CancellationToken cancellationToken);

    Task<int> CountCancelsAsync(Guid accountId, DateTimeOffset since, CancellationToken cancellationToken);

    Task<bool> HasPairAsync(Guid customerId, Guid riderId, DateTimeOffset since, CancellationToken cancellationToken);

    Task<Pause?> FindPauseAsync(Guid accountId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Pause>> ListPausesAsync(DateTimeOffset now, CancellationToken cancellationToken);

    void Add(Fine fine);

    void Add(FineCredit credit);

    void Add(CancelRecord record);

    void Add(Pause pause);

    Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken);
}
