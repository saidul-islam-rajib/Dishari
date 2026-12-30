using Platform.Rides.Domain.Areas;
using Platform.Rides.Domain.Prices;

namespace Platform.Rides.Application.Prices;

public interface IPriceStore
{
    Task<IReadOnlyList<PriceRule>> ListAsync(CancellationToken cancellationToken);

    Task<PriceRule?> FindAsync(RideAreaId areaId, string kind, CancellationToken cancellationToken);

    Task<IReadOnlyList<FixedPrice>> ListFixedAsync(CancellationToken cancellationToken);

    Task<FixedPrice?> FindFixedAsync(FixedPriceId id, CancellationToken cancellationToken);

    void Add(PriceRule rule);

    void Add(FixedPrice price);

    void Remove(FixedPrice price);
}

public interface IQuoteStore
{
    Task LockAsync(Guid accountId, CancellationToken cancellationToken);

    Task<Quote?> FindAsync(QuoteId id, CancellationToken cancellationToken);

    Task<int> CountAsync(Guid accountId, DateTimeOffset after, CancellationToken cancellationToken);

    void Add(Quote quote);

    Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken);
}
