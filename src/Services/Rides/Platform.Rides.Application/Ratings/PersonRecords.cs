using Platform.Application;
using Platform.Domain;
using Platform.Rides.Application.Trips;
using Platform.Rides.Application.Work;
using Platform.Rides.Domain.Ratings;
using Platform.Rides.Domain.Trips;
using Platform.Rides.Domain.Work;

namespace Platform.Rides.Application.Ratings;

public sealed record PersonRecord(TripPerson Person, double? Average, int Trips, long? Metres, IReadOnlyList<PraiseCount> Praise);

public sealed class RecordReader(
    IRatingStore ratings, IRatingChoices choices, ITripStore trips, IWorkStore riders, ISettings settings, TimeProvider clock)
{
    private const int Decimals = 1;

    public async Task<PersonRecord> ReadAsync(Guid accountId, TripPerson person, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var fewest = (await settings.ReadAsync(cancellationToken)).WholeNumber(RideSettings.FewestRatings);
        var sum = await ratings.SumAsync(accountId, person, now, cancellationToken);
        var rider = person == TripPerson.Rider ? await riders.FindAsync(accountId, cancellationToken) : null;
        return new PersonRecord(
            person,
            sum.Count >= fewest ? Math.Round(sum.Average, Decimals, MidpointRounding.AwayFromZero) : null,
            rider?.Trips ?? (person == TripPerson.Customer ? (await trips.FindCustomerAsync(accountId, cancellationToken))?.Rides ?? 0 : 0),
            rider?.Metres,
            sum.Count >= fewest
                ? await ratings.CountPraiseAsync(
                    accountId, person, [.. choices.All.Where(choice => choice.IsPraise).Select(choice => choice.Key)], now, cancellationToken)
                : []);
    }
}

public sealed record OwnRecords(PersonRecord AsCustomer, PersonRecord? AsRider);

public sealed record ReadOwnRecords : IQuery<OwnRecords>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadOwnRecordsHandler(RecordReader records, IWorkStore riders, ICurrentUser user) : IRequestHandler<ReadOwnRecords, OwnRecords>
{
    public async Task<Result<OwnRecords>> HandleAsync(ReadOwnRecords request, CancellationToken cancellationToken)
    {
        var account = user.AccountId!.Value;
        return new OwnRecords(
            await records.ReadAsync(account, TripPerson.Customer, cancellationToken),
            await riders.FindAsync(account, cancellationToken) is null
                ? null
                : await records.ReadAsync(account, TripPerson.Rider, cancellationToken));
    }
}

public sealed record ReadRiderRecord(Guid Id) : IQuery<PersonRecord>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadRiderRecordHandler(RecordReader records, IWorkStore riders) : IRequestHandler<ReadRiderRecord, PersonRecord>
{
    public async Task<Result<PersonRecord>> HandleAsync(ReadRiderRecord request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await riders.FindAsync(request.Id, cancellationToken) is { Standing.MayRide: true }
            ? await records.ReadAsync(request.Id, TripPerson.Rider, cancellationToken)
            : new Error(TripErrorCodes.Unknown, ErrorKind.NotFound, "id");
    }
}

public sealed record ReadOtherPerson(Guid Id) : IQuery<PersonRecord>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadOtherPersonHandler(ITripStore trips, RecordReader records, ICurrentUser user) : IRequestHandler<ReadOtherPerson, PersonRecord>
{
    public async Task<Result<PersonRecord>> HandleAsync(ReadOtherPerson request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var account = user.AccountId!.Value;
        return await trips.FindAsync(new TripId(request.Id), cancellationToken) is { } trip && trip.OtherOf(account) is { } other && other != Guid.Empty
            ? await records.ReadAsync(other, trip.CustomerId == account ? TripPerson.Rider : TripPerson.Customer, cancellationToken)
            : new Error(TripErrorCodes.Unknown, ErrorKind.NotFound, "id");
    }
}
