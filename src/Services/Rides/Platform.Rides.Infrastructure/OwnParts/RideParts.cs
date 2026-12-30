using Microsoft.EntityFrameworkCore;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Rides.Application.Prices;
using Platform.Rides.Application.Work;
using Platform.Rides.Domain.Prices;
using Platform.Rides.Domain.Work;
using Platform.Rides.Infrastructure.Persistence;

namespace Platform.Rides.Infrastructure.OwnParts;

internal sealed class RideParts(RidesContext context) : IOwnParts
{
    public IReadOnlyCollection<Type> Entities { get; } = [typeof(Quote), typeof(Rider)];

    public async Task<IReadOnlyDictionary<string, object>> ReadAsync(Guid accountId, CancellationToken cancellationToken) =>
        new Dictionary<string, object>
        {
            ["work"] = (await context.Riders.AsNoTracking()
                    .Where(rider => rider.Id == new RiderId(accountId))
                    .ToListAsync(cancellationToken))
                .Select(rider => new { rider.IsOnline, rider.OnlineSince, rider.OfflineSince, rider.WorkedBefore, rider.Choices, rider.Home, rider.Standing.Vehicle }),
            ["askedPrices"] = (await context.Quotes.AsNoTracking()
                    .Where(quote => quote.AccountId == accountId)
                    .OrderBy(quote => quote.MadeAt)
                    .ToListAsync(cancellationToken))
                .Select(quote => new { quote.MadeAt, quote.Content.Stops }),
        };
}

public sealed class LeavingConsumer(IQuoteStore quotes, IWorkStore work) : IEventConsumer<AccountDeleted>
{
    public async Task HandleAsync(AccountDeleted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        await quotes.ForgetAccountAsync(integrationEvent.AccountId, cancellationToken);
        await work.ForgetAccountAsync(integrationEvent.AccountId, cancellationToken);
    }
}
