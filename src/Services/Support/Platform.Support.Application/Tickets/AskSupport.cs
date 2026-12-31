using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Support.Contracts.Events;
using Platform.Support.Domain.Tickets;

namespace Platform.Support.Application.Tickets;

public sealed record TicketMessageView(Guid Id, bool IsFromTeam, string? Name, string Text, DateTimeOffset At);

public sealed record OwnTicketRow(
    Guid Id,
    long Number,
    TicketKind Kind,
    TicketState State,
    bool WantsCall,
    string? InCharge,
    DateTimeOffset OpenedAt,
    DateTimeOffset ChangedAt,
    DateTimeOffset? AnswerBy,
    bool CanGoOn,
    Guid? TripId = null,
    string? Complaint = null,
    bool IsSecondLook = false,
    bool CanAskAgain = false);

public sealed record OwnTicket(OwnTicketRow Ticket, IReadOnlyList<TicketMessageView> Messages);

public static class TicketText
{
    public const int Longest = 2000;

    public static void HasTicketText<T>(this IRuleBuilderInitial<T, string?> rule) => rule
        .Cascade(CascadeMode.Stop)
        .Must(text => !string.IsNullOrWhiteSpace(text)).WithErrorCode(RequestErrorCodes.Required)
        .MaximumLength(Longest).WithErrorCode(RequestErrorCodes.TooLong);
}

public sealed class OwnTickets(
    ITicketStore tickets, IPersonalData personalData, ISettings settings, ICurrentUser user, TimeProvider clock)
{
    public Guid AccountId => user.AccountId!.Value;

    public async Task<Result<SupportTicket>> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await tickets.FindAsync(new SupportTicketId(id), cancellationToken) is { } ticket && ticket.AccountId == AccountId
            ? ticket
            : new Error(TicketErrorCodes.Unknown, ErrorKind.NotFound, "id");

    public async Task<IReadOnlyList<OwnTicket>> ListAsync(CancellationToken cancellationToken)
    {
        var most = (await settings.ReadAsync(cancellationToken)).WholeNumber(SupportSettings.TicketsShown);
        var names = await tickets.ReadNamesAsync(cancellationToken);
        var reopen = await ReopenWithinAsync(cancellationToken);
        var own = await tickets.ListOwnAsync(AccountId, most, cancellationToken);
        var messages = (await tickets.ListMessagesAsync([.. own.Select(ticket => ticket.Id)], cancellationToken))
            .ToLookup(message => message.TicketId);
        return
        [
            .. own.Select(ticket => new OwnTicket(
                RowOf(ticket, names, reopen), TicketViews.Of(messages[ticket.Id], names, personalData))),
        ];
    }

    public async Task<OwnTicket> ShowAsync(
        SupportTicket ticket, CancellationToken cancellationToken, TicketMessage? added = null)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        var names = await tickets.ReadNamesAsync(cancellationToken);
        var messages = await tickets.ListMessagesAsync(ticket.Id, cancellationToken);
        return new OwnTicket(
            RowOf(ticket, names, await ReopenWithinAsync(cancellationToken)),
            TicketViews.Of(messages.Concat(added is null ? [] : [added]), names, personalData));
    }

    public async Task<TimeSpan> ReopenWithinAsync(CancellationToken cancellationToken) =>
        TimeSpan.FromDays((await settings.ReadAsync(cancellationToken)).WholeNumber(SupportSettings.TicketReopenDays));

    private OwnTicketRow RowOf(SupportTicket ticket, IReadOnlyDictionary<Guid, string> names, TimeSpan reopen) => new(
        ticket.Id.Value,
        ticket.Number,
        ticket.Kind,
        ticket.State,
        ticket.NumberContent is not null,
        ticket.InCharge is { } member ? names.GetValueOrDefault(member) : null,
        ticket.OpenedAt,
        ticket.ChangedAt,
        ticket.AnswerBy,
        ticket.CanGoOn(clock.GetUtcNow(), reopen),
        ticket.TripId,
        ticket.Complaint,
        ticket.IsSecondLook,
        ticket.MayAskAgain(clock.GetUtcNow(), reopen));
}

internal static class TicketViews
{
    public static IReadOnlyList<TicketMessageView> Of(
        IEnumerable<TicketMessage> messages, IReadOnlyDictionary<Guid, string> names, IPersonalData personalData) =>
    [
        .. messages.OrderBy(message => message.At).ThenBy(message => message.Id.Value).Select(message => new TicketMessageView(
            message.Id.Value,
            message.IsFromTeam,
            message.IsFromTeam ? names.GetValueOrDefault(message.By) : null,
            personalData.Reveal(message.TextContent),
            message.At)),
    ];
}

public sealed record StartTicket(Guid Id, TicketKind Kind, string? Text, bool WantsCall, RideQuestion? Ride = null) : ICommand<OwnTicket>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class StartTicketValidator : AbstractValidator<StartTicket>
{
    public StartTicketValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Kind).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.Text).HasTicketText();
    }
}

public sealed class StartTicketHandler(
    ITicketStore tickets,
    TicketRoom room,
    OwnTickets own,
    ComplaintDesk complaints,
    IEventPublisher publisher,
    ISettings settings,
    IPersonalData personalData,
    ICurrentUser user,
    TimeProvider clock) : IRequestHandler<StartTicket, OwnTicket>
{
    private static readonly TimeSpan _counted = TimeSpan.FromDays(1);

    public async Task<Result<OwnTicket>> HandleAsync(StartTicket request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var account = own.AccountId;
        var now = clock.GetUtcNow();
        var id = new SupportTicketId(request.Id);
        await tickets.LockAsync(account, cancellationToken);

        if (await tickets.FindAsync(id, cancellationToken) is not null)
        {
            var known = await own.FindAsync(request.Id, cancellationToken);
            return known.Succeeded
                ? await own.ShowAsync(known.Value, cancellationToken)
                : Result.Failure<OwnTicket>(known.Errors);
        }

        if (request.WantsCall && user.PhoneNumber is null)
        {
            return new Error(TicketErrorCodes.NumberNeeded, ErrorKind.Conflict, "wantsCall");
        }

        var ride = await complaints.CheckAsync(request, account, cancellationToken);

        if (!ride.Succeeded)
        {
            return Result.Failure<OwnTicket>(ride.Errors);
        }

        var most = (await settings.ReadAsync(cancellationToken)).WholeNumber(SupportSettings.TicketsADay);
        var goesFirst = ride.Value.Complaint is { IsSerious: true } serious && !await tickets.HasAboutTripAsync(account, serious.TripId, cancellationToken);

        if (!goesFirst && await tickets.CountAsync(account, now - _counted, cancellationToken) >= most)
        {
            return new Error(TicketErrorCodes.TooMany, ErrorKind.Limited);
        }

        var ask = new TicketAsk(
            ride.Value.Complaint is null ? request.Kind : TicketKind.Ride,
            request.WantsCall ? personalData.Protect(user.PhoneNumber!) : null,
            await room.AnswerByAsync(ride.Value.Complaint?.IsSerious ?? request.Kind == TicketKind.Hurt, cancellationToken),
            ride.Value.Complaint);
        var ticket = new SupportTicket(id, await tickets.NextNumberAsync(cancellationToken), account, ask, now);
        var message = new TicketMessage(
            new TicketMessageId(request.Id), id, account, isFromTeam: false, personalData.Protect(request.Text!.Trim()), now);
        await room.GiveAsync(ticket, cancellationToken);
        tickets.Add(ticket);
        tickets.Add(message);

        if (ride.Value.Complaint is { } made)
        {
            await publisher.PublishAsync(
                new RideComplaintMade(request.Id, made.TripId, account, made.IsSerious, now), made.TripId.ToString());
        }

        return await own.ShowAsync(ticket, cancellationToken, message);
    }
}

public sealed record WriteToSupport(Guid Id, Guid MessageId, string? Text) : ICommand<OwnTicket>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class WriteToSupportValidator : AbstractValidator<WriteToSupport>
{
    public WriteToSupportValidator()
    {
        RuleFor(request => request.MessageId).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Text).HasTicketText();
    }
}

public sealed class WriteToSupportHandler(
    ITicketStore tickets, TicketRoom room, OwnTickets own, ISettings settings, IPersonalData personalData, TimeProvider clock)
    : IRequestHandler<WriteToSupport, OwnTicket>
{
    private static readonly TimeSpan _counted = TimeSpan.FromDays(1);

    public async Task<Result<OwnTicket>> HandleAsync(WriteToSupport request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await tickets.LockAsync(request.Id, cancellationToken);
        var found = await own.FindAsync(request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<OwnTicket>(found.Errors);
        }

        var ticket = found.Value;
        var messageId = new TicketMessageId(request.MessageId);

        if (await tickets.FindMessageAsync(messageId, cancellationToken) is { } known)
        {
            return known.TicketId == ticket.Id
                ? await own.ShowAsync(ticket, cancellationToken)
                : new Error(TicketErrorCodes.Unknown, ErrorKind.NotFound, "messageId");
        }

        var now = clock.GetUtcNow();

        if (!ticket.CanGoOn(now, await own.ReopenWithinAsync(cancellationToken)))
        {
            return new Error(TicketErrorCodes.Closed, ErrorKind.Conflict);
        }

        var most = (await settings.ReadAsync(cancellationToken)).WholeNumber(SupportSettings.TicketMessagesADay);

        if (await tickets.CountMessagesAsync(own.AccountId, now - _counted, cancellationToken) >= most)
        {
            return new Error(TicketErrorCodes.TooManyMessages, ErrorKind.Limited);
        }

        if (ticket.Ask(await room.AnswerByAsync(ticket.IsSerious, cancellationToken), now))
        {
            room.Note(ticket, TicketStepKind.OpenedAgain, own.AccountId);
        }

        var message = new TicketMessage(
            messageId, ticket.Id, own.AccountId, isFromTeam: false, personalData.Protect(request.Text!.Trim()), now);
        tickets.Add(message);
        return await own.ShowAsync(ticket, cancellationToken, message);
    }
}

public sealed record CloseOwnTicket(Guid Id) : ICommand<OwnTicket>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class CloseOwnTicketHandler(ITicketStore tickets, TicketRoom room, OwnTickets own, TimeProvider clock)
    : IRequestHandler<CloseOwnTicket, OwnTicket>
{
    public async Task<Result<OwnTicket>> HandleAsync(CloseOwnTicket request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await tickets.LockAsync(request.Id, cancellationToken);
        var found = await own.FindAsync(request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<OwnTicket>(found.Errors);
        }

        if (found.Value.State != TicketState.Closed)
        {
            found.Value.Close(clock.GetUtcNow());
            room.Note(found.Value, TicketStepKind.Closed, own.AccountId);
        }

        return await own.ShowAsync(found.Value, cancellationToken);
    }
}

public sealed record ListOwnTickets : IQuery<IReadOnlyList<OwnTicket>>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ListOwnTicketsHandler(OwnTickets own) : IRequestHandler<ListOwnTickets, IReadOnlyList<OwnTicket>>
{
    public async Task<Result<IReadOnlyList<OwnTicket>>> HandleAsync(
        ListOwnTickets request, CancellationToken cancellationToken) =>
        Result.Success(await own.ListAsync(cancellationToken));
}

public sealed record ReadOwnTicket(Guid Id) : IQuery<OwnTicket>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadOwnTicketHandler(OwnTickets own) : IRequestHandler<ReadOwnTicket, OwnTicket>
{
    public async Task<Result<OwnTicket>> HandleAsync(ReadOwnTicket request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await own.FindAsync(request.Id, cancellationToken);
        return found.Succeeded
            ? await own.ShowAsync(found.Value, cancellationToken)
            : Result.Failure<OwnTicket>(found.Errors);
    }
}
