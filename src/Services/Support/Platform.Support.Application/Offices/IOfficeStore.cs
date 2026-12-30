using Platform.Support.Domain.Offices;

namespace Platform.Support.Application.Offices;

public interface IOfficeStore
{
    Task LockAsync(Guid id, CancellationToken cancellationToken);

    Task<long> NextNumberAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<SupportOffice>> ListAsync(CancellationToken cancellationToken);

    Task<SupportOffice?> FindAsync(SupportOfficeId id, CancellationToken cancellationToken);

    Task<OfficeVisit?> FindVisitAsync(OfficeVisitId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<OfficeVisit>> ListBookedAsync(SupportOfficeId id, DateTimeOffset after, CancellationToken cancellationToken);

    Task<IReadOnlyList<OfficeVisit>> ListOfDayAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken);

    Task<IReadOnlyList<OfficeVisit>> ListOwnAsync(Guid accountId, int most, CancellationToken cancellationToken);

    Task<int> CountAheadAsync(Guid accountId, DateTimeOffset now, CancellationToken cancellationToken);

    Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken);

    void Add(SupportOffice office);

    void Add(OfficeVisit visit);
}
