using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.RideNumbers;
using Platform.Accounts.Domain.Sessions;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.RideNumbers;

public interface IRideMeetings
{
    Task<RideMeeting?> FindAsync(Guid tripId, Guid riderId, CancellationToken cancellationToken);

    void Add(RideMeeting meeting);
}

public sealed record MetOnRide(Guid TripId, Guid CustomerId, Guid RiderId);

public sealed class RideMeetingNews(IRideMeetings meetings, IIdentifierSource identifiers, TimeProvider clock)
{
    public async Task BeginAsync(MetOnRide ride, DateTimeOffset at, CancellationToken cancellationToken) =>
        (await FindAsync(ride, cancellationToken)).Begin(at, clock.GetUtcNow());

    public async Task EndAsync(MetOnRide ride, DateTimeOffset at, CancellationToken cancellationToken) =>
        (await FindAsync(ride, cancellationToken)).End(at, clock.GetUtcNow());

    private async Task<RideMeeting> FindAsync(MetOnRide ride, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ride);

        if (await meetings.FindAsync(ride.TripId, ride.RiderId, cancellationToken) is { } known)
        {
            return known;
        }

        var meeting = new RideMeeting(new RideMeetingId(identifiers.Next()), ride.TripId, ride.CustomerId, ride.RiderId, clock.GetUtcNow());
        meetings.Add(meeting);
        return meeting;
    }
}

public sealed record NumberChoice(bool IsShown);

public sealed record ShowNumber(bool IsShown) : ICommand<NumberChoice>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ShowNumberHandler(IAccountStore accounts, ICurrentUser user) : IRequestHandler<ShowNumber, NumberChoice>
{
    public async Task<Result<NumberChoice>> HandleAsync(ShowNumber request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await accounts.FindAsync(new AccountId(user.AccountId!.Value), cancellationToken) is not { } account)
        {
            return new Error(SessionErrorCodes.Ended, ErrorKind.Unauthenticated);
        }

        if (request.IsShown && account.NumberContent is null)
        {
            return new Error(RideNumberErrorCodes.NoNumber, ErrorKind.Conflict);
        }

        account.ShowNumber(request.IsShown);
        return new NumberChoice(account.ShowsNumber);
    }
}

public sealed record RideNumber(string Number);

public sealed record ReadRideNumber(Guid Id) : IQuery<RideNumber>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadRideNumberHandler(IRideMeetings meetings, IAccountStore accounts, IPersonalData personalData, ICurrentUser user)
    : IRequestHandler<ReadRideNumber, RideNumber>
{
    public async Task<Result<RideNumber>> HandleAsync(ReadRideNumber request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var meeting = await meetings.FindAsync(request.Id, user.AccountId!.Value, cancellationToken);
        var customer = meeting is not null && meeting.IsRunning()
            ? await accounts.FindAsync(new AccountId(meeting.CustomerId), cancellationToken)
            : null;

        return customer is { ShowsNumber: true, NumberContent: { } number }
            ? new RideNumber(personalData.Reveal(number))
            : new Error(RideNumberErrorCodes.Hidden, ErrorKind.NotFound);
    }
}
