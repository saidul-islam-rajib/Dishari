using Platform.Application;
using Platform.Domain;
using Platform.Support.Application.Access;
using Platform.Support.Application.Alerts;
using Platform.Support.Domain.Tickets;

namespace Platform.Support.Application.Tickets;

public sealed class TicketRoom(
    ITicketStore tickets,
    IDutyStore duty,
    IStaffFinder staff,
    ISettings settings,
    LocalCalendar calendar,
    IUnitOfWork work,
    IIdentifierSource identifiers,
    TimeProvider clock)
{
    public async Task<DateTimeOffset> AnswerByAsync(bool isSerious, CancellationToken cancellationToken)
    {
        var values = await settings.ReadAsync(cancellationToken);
        var now = clock.GetUtcNow();
        return isSerious
            ? now.AddMinutes(values.WholeNumber(SupportSettings.HurtAnswerMinutes))
            : new SupportHours(
                    values.WholeNumber(SupportSettings.OpensAt), values.WholeNumber(SupportSettings.ClosesAt), calendar.Zone)
                .Add(now, TimeSpan.FromHours(values.WholeNumber(SupportSettings.TicketAnswerHours)));
    }

    public async Task GiveAsync(SupportTicket ticket, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ticket);

        if (await ChooseAsync(ticket, await staff.ListAllowedAsync(Permissions.AnswerTickets, cancellationToken), cancellationToken) is { } member)
        {
            ticket.Give(member);
            Note(ticket, TicketStepKind.Given, null, member);
        }
    }

    public void Note(SupportTicket ticket, TicketStepKind kind, Guid? by, Guid? to = null)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        tickets.Add(new TicketStep(new TicketStepId(identifiers.Next()), ticket.Id, kind, by, to, clock.GetUtcNow()));
    }

    public async Task WatchAsync(CancellationToken cancellationToken)
    {
        var members = await staff.ListAllowedAsync(Permissions.AnswerTickets, cancellationToken);

        if (members.Count == 0)
        {
            return;
        }

        foreach (var id in await tickets.ListWithoutPersonAsync(members, cancellationToken))
        {
            await ChangeAsync(id, ticket => GiveAsync(ticket, cancellationToken), cancellationToken);
        }

        foreach (var id in await tickets.ListLateAsync(clock.GetUtcNow(), cancellationToken))
        {
            await ChangeAsync(id, ticket => PassLateAsync(ticket, cancellationToken), cancellationToken);
        }
    }

    private Task<Result<Unit>> ChangeAsync(SupportTicketId id, Func<SupportTicket, Task> change, CancellationToken cancellationToken) =>
        work.ExecuteAsync(
            async token =>
            {
                await tickets.LockAsync(id.Value, token);

                if (await tickets.FindAsync(id, token) is { State: not TicketState.Closed } ticket)
                {
                    await change(ticket);
                }

                return Result.Success(Unit.Value);
            },
            keepChangesOnFailure: false,
            cancellationToken);

    private async Task PassLateAsync(SupportTicket ticket, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();

        if (!ticket.IsLate(now) || ticket.LateAt is not null)
        {
            return;
        }

        ticket.PassLate(now);
        var seniors = await staff.ListAllowedAsync(Permissions.LeadTickets, cancellationToken);

        if (!seniors.Contains(ticket.InCharge.GetValueOrDefault())
            && await ChooseAsync(ticket, seniors, cancellationToken) is { } senior)
        {
            ticket.Give(senior);
        }

        Note(ticket, TicketStepKind.PassedOnLate, null, ticket.InCharge);
    }

    private async Task<Guid?> ChooseAsync(SupportTicket ticket, IReadOnlyList<Guid> allowed, CancellationToken cancellationToken)
    {
        var members = allowed.Where(member => ticket.RefuseOf(member) is null).ToList();

        if (members.Count == 0)
        {
            return null;
        }

        var onDuty = (await duty.ListAsync(clock.GetUtcNow(), cancellationToken)).Select(member => member.Id.Value).ToHashSet();
        var open = await tickets.CountOpenAsync(cancellationToken);
        return members
            .OrderByDescending(onDuty.Contains)
            .ThenBy(member => open.GetValueOrDefault(member))
            .ThenBy(member => member)
            .First();
    }
}
