using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Support.Domain.Tickets;

namespace Platform.Support.Application.Tickets;

public interface IComplaintChoices
{
    IReadOnlyList<ComplaintChoice> All { get; }
}

public sealed record RidePlace(double Latitude, double Longitude, string? Name);

public sealed record RidePrice(string Kind, long Paisa);

public sealed record RideFacts(
    bool IsRider,
    Guid? OtherId,
    string State,
    string Kind,
    DateTimeOffset BookedAt,
    DateTimeOffset? AcceptedAt,
    DateTimeOffset? ArrivedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? EndedAt,
    IReadOnlyList<RidePlace> Booked,
    RidePlace? Left,
    int? LeftMetresAway,
    string? EndReason,
    int BookedMetres,
    int? DrivenMetres,
    IReadOnlyList<RidePrice> Price,
    long TotalPaisa,
    long ToPayPaisa,
    string PayWay,
    bool CustomerSaysPaid,
    bool RiderSaysPaid);

public sealed record AskedFacts(bool IsKnown, RideFacts? Facts);

public interface IRideFacts
{
    Task<AskedFacts> AskAsync(Guid tripId, Guid accountId, CancellationToken cancellationToken);
}

public sealed record RideQuestion(Guid TripId, string? Complaint);

public sealed record CheckedRide(RideComplaint? Complaint);

public sealed class ComplaintDesk(IRideFacts rides, IComplaintChoices choices)
{
    public async Task<Result<CheckedRide>> CheckAsync(StartTicket request, Guid account, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Ride is not { } asked)
        {
            return request.Kind == TicketKind.Ride
                ? new Error(RequestErrorCodes.Required, ErrorKind.Invalid, "ride")
                : new CheckedRide(null);
        }

        if (choices.All.SingleOrDefault(choice => choice.Key == asked.Complaint) is not { } chosen)
        {
            return new Error(TicketErrorCodes.WrongComplaint, ErrorKind.Invalid, "ride.complaint");
        }

        var answer = await rides.AskAsync(asked.TripId, account, cancellationToken);

        if (!answer.IsKnown)
        {
            return new Error(TicketErrorCodes.UnknownRide, ErrorKind.NotFound, "ride.tripId");
        }

        return answer.Facts is { } facts && !chosen.Fits(facts.IsRider)
            ? new Error(TicketErrorCodes.WrongComplaint, ErrorKind.Invalid, "ride.complaint")
            : new CheckedRide(new RideComplaint(asked.TripId, chosen.Key, chosen.IsSerious, answer.Facts?.OtherId));
    }
}

public sealed record ListComplaints : IQuery<IReadOnlyList<ComplaintChoice>>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ListComplaintsHandler(IComplaintChoices choices) : IRequestHandler<ListComplaints, IReadOnlyList<ComplaintChoice>>
{
    public Task<Result<IReadOnlyList<ComplaintChoice>>> HandleAsync(ListComplaints request, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success(choices.All));
}

public sealed record AskSecondLook(Guid Id, Guid MessageId, string? Text) : ICommand<OwnTicket>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class AskSecondLookValidator : AbstractValidator<AskSecondLook>
{
    public AskSecondLookValidator()
    {
        RuleFor(request => request.MessageId).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Text).HasTicketText();
    }
}

public sealed class AskSecondLookHandler(ITicketStore tickets, TicketRoom room, OwnTickets own, IPersonalData personalData, TimeProvider clock)
    : IRequestHandler<AskSecondLook, OwnTicket>
{
    public async Task<Result<OwnTicket>> HandleAsync(AskSecondLook request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await tickets.LockAsync(request.Id, cancellationToken);
        var found = await own.FindAsync(request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<OwnTicket>(found.Errors);
        }

        var ticket = found.Value;
        var id = new TicketMessageId(request.MessageId);

        if (await tickets.FindMessageAsync(id, cancellationToken) is { } known && known.TicketId == ticket.Id)
        {
            return await own.ShowAsync(ticket, cancellationToken);
        }

        var now = clock.GetUtcNow();

        if (!ticket.MayAskAgain(now, await own.ReopenWithinAsync(cancellationToken)))
        {
            return new Error(TicketErrorCodes.NoSecondLook, ErrorKind.Conflict);
        }

        ticket.LookAgain(await room.AnswerByAsync(ticket.IsSerious, cancellationToken), now);
        room.Note(ticket, TicketStepKind.LookedAgain, own.AccountId);
        await room.GiveAsync(ticket, cancellationToken);
        var message = new TicketMessage(id, ticket.Id, own.AccountId, isFromTeam: false, personalData.Protect(request.Text!.Trim()), now);
        tickets.Add(message);
        return await own.ShowAsync(ticket, cancellationToken, message);
    }
}
