using Platform.Rides.Domain.Work;

namespace Platform.Rides.Application.Work;

public interface IWorkStore
{
    Task LockAsync(Guid accountId, CancellationToken cancellationToken);

    Task<Rider?> FindAsync(Guid accountId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> ListSilentAsync(DateTimeOffset seenBefore, CancellationToken cancellationToken);

    Task<IReadOnlyList<RiskNotice>> ListNoticesAsync(DateTimeOffset now, CancellationToken cancellationToken);

    Task<RiskNotice?> FindNoticeAsync(RiskNoticeId id, CancellationToken cancellationToken);

    Task<StreetCode?> FindStreetCodeAsync(Guid accountId, CancellationToken cancellationToken);

    Task<StreetCode?> FindStreetCodeAsync(string code, DateTimeOffset now, CancellationToken cancellationToken);

    void Add(Rider rider);

    void Add(StreetCode code);

    void Remove(StreetCode code);

    void Add(RiskNotice notice);

    Task CountTripAsync(Guid accountId, int metres, CancellationToken cancellationToken);

    Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken);
}
