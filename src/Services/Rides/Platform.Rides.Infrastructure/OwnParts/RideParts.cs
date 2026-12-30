using Microsoft.EntityFrameworkCore;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Rides.Application.Prices;
using Platform.Rides.Domain.Prices;
using Platform.Rides.Infrastructure.Persistence;

namespace Platform.Rides.Infrastructure.OwnParts;

internal sealed class RideParts(RidesContext context) : IOwnParts
{
    public IReadOnlyCollection<Type> Entities { get; } = [typeof(Quote)];

    public async Task<IReadOnlyDictionary<string, object>> ReadAsync(Guid accountId, CancellationToken cancellationToken) =>
        new Dictionary<string, object>
        {
            ["askedPrices"] = (await context.Quotes.AsNoTracking()
                    .Where(quote => quote.AccountId == accountId)
                    .OrderBy(quote => quote.MadeAt)
                    .ToListAsync(cancellationToken))
                .Select(quote => new { quote.MadeAt, quote.Content.Stops }),
        };
}

public sealed class LeavingConsumer(IQuoteStore quotes) : IEventConsumer<AccountDeleted>
{
    public Task HandleAsync(AccountDeleted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return quotes.ForgetAccountAsync(integrationEvent.AccountId, cancellationToken);
    }
}
