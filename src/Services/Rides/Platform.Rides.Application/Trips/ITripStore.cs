using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Trips;

public interface ITripStore
{
    Task LockAsync(Guid id, CancellationToken cancellationToken);

    Task<Trip?> FindAsync(TripId id, CancellationToken cancellationToken);

    Task<bool> IsQuoteUsedAsync(Guid quoteId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Trip>> ListOpenAsync(Guid customerId, CancellationToken cancellationToken);

    Task<Trip?> FindOfRiderAsync(Guid riderId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Trip>> ListUnsettledAsync(DateTimeOffset gotBefore, CancellationToken cancellationToken);

    Task<Customer?> FindCustomerAsync(Guid accountId, CancellationToken cancellationToken);

    Task<IReadOnlyList<CheckCase>> ListCasesAsync(CancellationToken cancellationToken);

    Task<CheckCase?> FindCaseAsync(CheckCaseId id, CancellationToken cancellationToken);

    void Add(Trip trip);

    void Add(Customer customer);

    void Add(CheckCase check);

    void Remove(CheckCase check);

    Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken);
}
