using Microsoft.EntityFrameworkCore;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Rides.Application.Fines;
using Platform.Rides.Application.Offers;
using Platform.Rides.Application.Prices;
using Platform.Rides.Application.Ratings;
using Platform.Rides.Application.Trips;
using Platform.Rides.Application.Work;
using Platform.Rides.Domain.Fines;
using Platform.Rides.Domain.Offers;
using Platform.Rides.Domain.Prices;
using Platform.Rides.Domain.Ratings;
using Platform.Rides.Domain.Trips;
using Platform.Rides.Domain.Work;
using Platform.Rides.Infrastructure.Persistence;

namespace Platform.Rides.Infrastructure.OwnParts;

internal sealed class RideParts(RidesContext context, TripWriter writer, IPersonalData personalData) : IOwnParts
{
    public IReadOnlyCollection<Type> Entities { get; } = [typeof(Quote), typeof(Rider), typeof(Trip), typeof(Customer), typeof(Offer), typeof(Avoidance), typeof(StreetCode), typeof(Fine), typeof(FineCredit), typeof(CancelRecord), typeof(Pause), typeof(Rating)];

    public async Task<IReadOnlyDictionary<string, object>> ReadAsync(Guid accountId, CancellationToken cancellationToken) =>
        new Dictionary<string, object>
        {
            ["work"] = (await context.Riders.AsNoTracking()
                    .Where(rider => rider.Id == new RiderId(accountId))
                    .ToListAsync(cancellationToken))
                .Select(rider => new { rider.IsOnline, rider.OnlineSince, rider.OfflineSince, rider.WorkedBefore, rider.Choices, rider.Home, rider.Standing.Vehicle, rider.Trips, rider.Metres }),
            ["customer"] = await context.Customers.AsNoTracking()
                .Where(customer => customer.Id == new CustomerId(accountId))
                .Select(customer => new { customer.IsChecked, customer.IsWoman, customer.Rides })
                .ToListAsync(cancellationToken),
            ["rides"] = (await context.Trips.AsNoTracking()
                    .Where(trip => trip.CustomerId == accountId)
                    .OrderBy(trip => trip.BookedAt)
                    .ToListAsync(cancellationToken))
                .Select(writer.ForCustomer),
            ["drivenRides"] = (await context.Trips.AsNoTracking()
                    .Where(trip => trip.RiderId == accountId)
                    .OrderBy(trip => trip.AcceptedAt)
                    .ToListAsync(cancellationToken))
                .Select(trip => new { trip.State, trip.AcceptedAt, trip.StartedAt, trip.ClosedAt, trip.Plan.Route.Metres, trip.Ending?.TotalPaisa }),
            ["offers"] = await context.Offers.AsNoTracking()
                .Where(offer => offer.RiderId == accountId)
                .OrderBy(offer => offer.SentAt)
                .Select(offer => new { offer.SentAt, offer.State, offer.Metres })
                .ToListAsync(cancellationToken),
            ["neverAgain"] = await context.Avoidances.AsNoTracking()
                .Where(one => one.AccountId == accountId)
                .OrderBy(one => one.At)
                .Select(one => new { one.At })
                .ToListAsync(cancellationToken),
            ["fines"] = (await context.Fines.AsNoTracking()
                    .Where(fine => fine.AccountId == accountId)
                    .OrderBy(fine => fine.GivenAt)
                    .ToListAsync(cancellationToken))
                .Select(fine => new
                {
                    fine.Paisa,
                    fine.GivenAt,
                    fine.State,
                    Question = fine.Question is { } question ? personalData.Reveal(question.WordsContent) : null,
                    fine.Question?.Answer,
                }),
            ["fineCredits"] = await context.FineCredits.AsNoTracking()
                .Where(credit => credit.AccountId == accountId)
                .OrderBy(credit => credit.GivenAt)
                .Select(credit => new { credit.Paisa, credit.Reason, credit.State, credit.GivenAt })
                .ToListAsync(cancellationToken),
            ["cancelledRides"] = await context.CancelRecords.AsNoTracking()
                .Where(record => (record.By == TripPerson.Customer ? record.CustomerId : record.RiderId) == accountId)
                .OrderBy(record => record.At)
                .Select(record => new { record.Reason, record.Cause, record.At })
                .ToListAsync(cancellationToken),
            ["pauses"] = await context.Pauses.AsNoTracking()
                .Where(pause => pause.Id == new PauseId(accountId))
                .Select(pause => new { pause.GivenAt, pause.Until, pause.Times })
                .ToListAsync(cancellationToken),
            ["ratingsGiven"] = await context.Ratings.AsNoTracking()
                .Where(rating => rating.ById == accountId)
                .OrderBy(rating => rating.At)
                .Select(rating => new { rating.About, rating.Stars, rating.Choices, rating.At })
                .ToListAsync(cancellationToken),
            ["ratingsReceived"] = await context.Ratings.AsNoTracking()
                .Where(rating => rating.AboutId == accountId)
                .OrderBy(rating => rating.Stars)
                .Select(rating => new { rating.About, rating.Stars })
                .ToListAsync(cancellationToken),
            ["askedPrices"] = (await context.Quotes.AsNoTracking()
                    .Where(quote => quote.AccountId == accountId)
                    .OrderBy(quote => quote.MadeAt)
                    .ToListAsync(cancellationToken))
                .Select(quote => new { quote.MadeAt, quote.Content.Stops }),
        };
}

public sealed class LeavingConsumer(IQuoteStore quotes, IWorkStore work, ITripStore trips, IOfferStore offers, IFineStore fines, IRatingStore ratings) : IEventConsumer<AccountDeleted>
{
    public async Task HandleAsync(AccountDeleted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        await quotes.ForgetAccountAsync(integrationEvent.AccountId, cancellationToken);
        await trips.ForgetAccountAsync(integrationEvent.AccountId, cancellationToken);
        await fines.ForgetAccountAsync(integrationEvent.AccountId, cancellationToken);
        await ratings.ForgetAccountAsync(integrationEvent.AccountId, cancellationToken);
        await offers.ForgetAccountAsync(integrationEvent.AccountId, cancellationToken);
        await work.ForgetAccountAsync(integrationEvent.AccountId, cancellationToken);
    }
}
