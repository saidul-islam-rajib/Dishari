using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Support.Application.Access;
using Platform.Support.Application.Alerts;
using Platform.Support.Contracts.Events;
using Platform.Support.Domain.Tickets;

namespace Platform.Support.Application.Tickets;

public sealed record TicketRow(
    Guid Id,
    long Number,
    TicketKind Kind,
    TicketState State,
    Guid? InCharge,
    bool WantsCall,
    DateTimeOffset OpenedAt,
    DateTimeOffset ChangedAt,
    DateTimeOffset? AnswerBy,
    bool IsLate,
    bool IsSerious = false,
    Guid? TripId = null,
    string? Complaint = null,
    bool IsSecondLook = false);

public sealed record TicketStepView(TicketStepKind Kind, Guid? By, Guid? To, bool IsByRider, DateTimeOffset At);

public sealed record TicketForTeam(
    TicketRow Ticket, string? PhoneNumber, IReadOnlyList<TicketMessageView> Messages, IReadOnlyList<TicketStepView> Steps, RideFacts? Ride = null);

public sealed record TicketMember(Guid AccountId, string? Name, int Open, bool IsOnDuty, bool IsSenior);

public sealed class TicketDesk(
    ITicketStore tickets, IRideFacts rides, IPersonalData personalData, ICurrentUser user, TimeProvider clock)
{
    public Guid MemberId => user.AccountId!.Value;

    public async Task<Result<SupportTicket>> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        await tickets.LockAsync(id, cancellationToken);
        return await tickets.FindAsync(new SupportTicketId(id), cancellationToken) is { } ticket
            ? ticket
            : new Error(TicketErrorCodes.Unknown, ErrorKind.NotFound, "id");
    }

    public async Task<Result<SupportTicket>> FindOwnAsync(Guid id, CancellationToken cancellationToken)
    {
        var found = await FindAsync(id, cancellationToken);

        if (!found.Succeeded)
        {
            return found;
        }

        var turn = found.Value.CheckTurn(MemberId);
        return turn.Succeeded ? found : Result.Failure<SupportTicket>(turn.Errors);
    }

    public TicketRow RowOf(SupportTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        return new TicketRow(
            ticket.Id.Value,
            ticket.Number,
            ticket.Kind,
            ticket.State,
            ticket.InCharge,
            ticket.NumberContent is not null,
            ticket.OpenedAt,
            ticket.ChangedAt,
            ticket.AnswerBy,
            ticket.IsLate(clock.GetUtcNow()),
            ticket.IsSerious,
            ticket.TripId,
            ticket.Complaint,
            ticket.IsSecondLook);
    }

    public async Task<TicketForTeam> ShowAsync(SupportTicket ticket, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        var names = await tickets.ReadNamesAsync(cancellationToken);
        var messages = await tickets.ListMessagesAsync(ticket.Id, cancellationToken);
        var steps = await tickets.ListStepsAsync(ticket.Id, cancellationToken);
        var isTheirs = ticket.CheckTurn(MemberId).Succeeded;
        var showsNumber = ticket.NumberContent is not null && isTheirs;
        return new TicketForTeam(
            RowOf(ticket),
            showsNumber ? personalData.Reveal(ticket.NumberContent!) : null,
            TicketViews.Of(messages, names, personalData),
            [.. steps.OrderBy(step => step.At).ThenBy(step => step.Id.Value).Select(step => new TicketStepView(
                step.Kind,
                step.By == ticket.AccountId ? null : step.By,
                step.To,
                step.By == ticket.AccountId,
                step.At))],
            isTheirs && ticket.TripId is { } trip ? (await rides.AskAsync(trip, ticket.AccountId, cancellationToken)).Facts : null);
    }
}

public sealed record ListTickets : IQuery<IReadOnlyList<TicketRow>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.AnswerTickets);
}

public sealed class ListTicketsHandler(ITicketStore tickets, TicketDesk desk, ISettings settings)
    : IRequestHandler<ListTickets, IReadOnlyList<TicketRow>>
{
    public async Task<Result<IReadOnlyList<TicketRow>>> HandleAsync(ListTickets request, CancellationToken cancellationToken)
    {
        var most = (await settings.ReadAsync(cancellationToken)).WholeNumber(SupportSettings.TicketsShown);
        return Result.Success<IReadOnlyList<TicketRow>>([.. (await tickets.ListAsync(most, cancellationToken)).Select(desk.RowOf)]);
    }
}

public sealed record ReadTicket(Guid Id) : IQuery<TicketForTeam>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.AnswerTickets);
}

public sealed class ReadTicketHandler(ITicketStore tickets, TicketDesk desk) : IRequestHandler<ReadTicket, TicketForTeam>
{
    public async Task<Result<TicketForTeam>> HandleAsync(ReadTicket request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await tickets.FindAsync(new SupportTicketId(request.Id), cancellationToken) is { } ticket
            ? await desk.ShowAsync(ticket, cancellationToken)
            : new Error(TicketErrorCodes.Unknown, ErrorKind.NotFound, "id");
    }
}

public sealed record ListTicketMembers : IQuery<IReadOnlyList<TicketMember>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.AnswerTickets);
}

public sealed class ListTicketMembersHandler(ITicketStore tickets, IDutyStore duty, IStaffFinder staff, TimeProvider clock)
    : IRequestHandler<ListTicketMembers, IReadOnlyList<TicketMember>>
{
    public async Task<Result<IReadOnlyList<TicketMember>>> HandleAsync(
        ListTicketMembers request, CancellationToken cancellationToken)
    {
        var names = await tickets.ReadNamesAsync(cancellationToken);
        var open = await tickets.CountOpenAsync(cancellationToken);
        var seniors = await staff.ListAllowedAsync(Permissions.LeadTickets, cancellationToken);
        var onDuty = (await duty.ListAsync(clock.GetUtcNow(), cancellationToken)).Select(member => member.Id.Value).ToHashSet();
        return Result.Success<IReadOnlyList<TicketMember>>(
        [
            .. (await staff.ListAllowedAsync(Permissions.AnswerTickets, cancellationToken))
                .Select(member => new TicketMember(
                    member,
                    names.GetValueOrDefault(member),
                    open.GetValueOrDefault(member),
                    onDuty.Contains(member),
                    seniors.Contains(member)))
                .OrderBy(member => member.Name is null).ThenBy(member => member.Name, StringComparer.Ordinal)
                .ThenBy(member => member.AccountId),
        ]);
    }
}

public sealed record AnswerTicket(Guid Id, Guid MessageId, string? Text) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.AnswerTickets);

    public AuditSubject Audit => new("support_tickets.answer", Id.ToString(), null) { NeedsReason = false };
}

public sealed class AnswerTicketValidator : AbstractValidator<AnswerTicket>
{
    public AnswerTicketValidator()
    {
        RuleFor(request => request.MessageId).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Text).HasTicketText();
    }
}

public sealed class AnswerTicketHandler(
    ITicketStore tickets, TicketDesk desk, IPersonalData personalData, IEventPublisher publisher, TimeProvider clock)
    : IRequestHandler<AnswerTicket, Unit>
{
    public async Task<Result<Unit>> HandleAsync(AnswerTicket request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await desk.FindOwnAsync(request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<Unit>(found.Errors);
        }

        if (await tickets.FindMemberAsync(new SupportMemberId(desk.MemberId), cancellationToken) is null)
        {
            return new Error(TicketErrorCodes.NameNeeded, ErrorKind.Conflict);
        }

        var messageId = new TicketMessageId(request.MessageId);

        if (await tickets.FindMessageAsync(messageId, cancellationToken) is { } known)
        {
            return known.TicketId == found.Value.Id
                ? Unit.Value
                : new Error(TicketErrorCodes.Unknown, ErrorKind.NotFound, "messageId");
        }

        var now = clock.GetUtcNow();
        found.Value.Answer(now);
        tickets.Add(new TicketMessage(
            messageId, found.Value.Id, desk.MemberId, isFromTeam: true, personalData.Protect(request.Text!.Trim()), now));
        await publisher.PublishAsync(new TicketAnswered(request.Id, found.Value.AccountId, now), found.Value.AccountId.ToString());
        return Unit.Value;
    }
}

public sealed record NoteTicketCall(Guid Id) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.AnswerTickets);

    public AuditSubject Audit => new("support_tickets.call", Id.ToString(), null) { NeedsReason = false };
}

public sealed class NoteTicketCallHandler(TicketDesk desk, TicketRoom room) : IRequestHandler<NoteTicketCall, Unit>
{
    public async Task<Result<Unit>> HandleAsync(NoteTicketCall request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await desk.FindOwnAsync(request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<Unit>(found.Errors);
        }

        room.Note(found.Value, TicketStepKind.Called, desk.MemberId);
        return Unit.Value;
    }
}

public sealed record CloseTicket(Guid Id) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.AnswerTickets);

    public AuditSubject Audit => new("support_tickets.close", Id.ToString(), null) { NeedsReason = false };
}

public sealed class CloseTicketHandler(TicketDesk desk, TicketRoom room, TimeProvider clock) : IRequestHandler<CloseTicket, Unit>
{
    public async Task<Result<Unit>> HandleAsync(CloseTicket request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await desk.FindOwnAsync(request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<Unit>(found.Errors);
        }

        found.Value.Close(clock.GetUtcNow());
        room.Note(found.Value, TicketStepKind.Closed, desk.MemberId);
        return Unit.Value;
    }
}

public sealed record GiveTicket(Guid Id, Guid To) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.AnswerTickets);

    public AuditSubject Audit => new("support_tickets.give", Id.ToString(), null) { NeedsReason = false };
}

public sealed class GiveTicketHandler(TicketDesk desk, TicketRoom room, IPermissionChecker permissions)
    : IRequestHandler<GiveTicket, Unit>
{
    public async Task<Result<Unit>> HandleAsync(GiveTicket request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await desk.FindAsync(request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<Unit>(found.Errors);
        }

        if (found.Value.State == TicketState.Closed)
        {
            return new Error(TicketErrorCodes.Closed, ErrorKind.Conflict);
        }

        if (!await permissions.IsAllowedAsync(request.To, Permissions.AnswerTickets, cancellationToken))
        {
            return new Error(TicketErrorCodes.UnknownMember, ErrorKind.NotFound, "to");
        }

        if (found.Value.RefuseOf(request.To) is { } refused)
        {
            return refused;
        }

        if (found.Value.InCharge != request.To)
        {
            found.Value.Give(request.To);
            room.Note(found.Value, TicketStepKind.Given, desk.MemberId, request.To);
        }

        return Unit.Value;
    }
}

public sealed record ChangeSupportName(string? Name) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.AnswerTickets);

    public AuditSubject Audit => new("support_tickets.name", "own", null) { NeedsReason = false };
}

public sealed class ChangeSupportNameValidator : AbstractValidator<ChangeSupportName>
{
    public const int Longest = 60;

    public ChangeSupportNameValidator() => RuleFor(request => request.Name)
        .Cascade(CascadeMode.Stop)
        .Must(name => !string.IsNullOrWhiteSpace(name)).WithErrorCode(RequestErrorCodes.Required)
        .MaximumLength(Longest).WithErrorCode(RequestErrorCodes.TooLong);
}

public sealed class ChangeSupportNameHandler(ITicketStore tickets, TicketDesk desk) : IRequestHandler<ChangeSupportName, Unit>
{
    public async Task<Result<Unit>> HandleAsync(ChangeSupportName request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = new SupportMemberId(desk.MemberId);
        var name = request.Name!.Trim();

        if (await tickets.FindMemberAsync(id, cancellationToken) is { } member)
        {
            member.Rename(name);
        }
        else
        {
            tickets.Add(new SupportMember(id, name));
        }

        return Unit.Value;
    }
}
