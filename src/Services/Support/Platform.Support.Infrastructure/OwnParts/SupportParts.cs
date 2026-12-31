using Microsoft.EntityFrameworkCore;
using Platform.Application;
using Platform.Support.Domain.Alerts;
using Platform.Support.Domain.Contacts;
using Platform.Support.Domain.Offices;
using Platform.Support.Domain.Safety;
using Platform.Support.Domain.Sharing;
using Platform.Support.Domain.Tickets;
using Platform.Support.Infrastructure.Persistence;

namespace Platform.Support.Infrastructure.OwnParts;

internal sealed class SupportParts(SupportContext context, IPersonalData personalData) : IOwnParts
{
    public IReadOnlyCollection<Type> Entities { get; } =
        [typeof(EmergencyContact), typeof(ContactAsk), typeof(EmergencyAlert), typeof(SupportTicket), typeof(OfficeVisit), typeof(ShareChoice), typeof(ShareMessage), typeof(SafetyQuestion)];

    public async Task<IReadOnlyDictionary<string, object>> ReadAsync(Guid accountId, CancellationToken cancellationToken) =>
        new Dictionary<string, object>
        {
            ["emergencyContacts"] = (await context.EmergencyContacts.AsNoTracking()
                    .Where(contact => contact.AccountId == accountId)
                    .OrderBy(contact => contact.AskedAt)
                    .ToListAsync(cancellationToken))
                .Select(contact => new
                {
                    contact.Name,
                    Number = Reveal(contact.NumberContent),
                    contact.State,
                    contact.AskedAt,
                    contact.AnsweredAt,
                }),
            ["rideSharing"] = (await context.ShareChoices.AsNoTracking()
                    .Where(choice => choice.Id == new ShareChoiceId(accountId))
                    .ToListAsync(cancellationToken))
                .Select(choice => new { choice.Wish.IsOn, choice.Wish.EveryRide, choice.Wish.Hours, choice.ChosenAt }),
            ["sharedRideMessages"] = await context.ShareMessages.AsNoTracking()
                .Where(message => message.AccountId == accountId)
                .OrderBy(message => message.At)
                .Select(message => new { message.At, message.WasSent })
                .ToListAsync(cancellationToken),
            ["safetyQuestions"] = await context.SafetyQuestions.AsNoTracking()
                .Where(question => question.AccountId == accountId)
                .OrderBy(question => question.AskedAt)
                .Select(question => new { question.Reason, question.Place, question.AskedAt, question.Answer, question.AnsweredAt })
                .ToListAsync(cancellationToken),
            ["contactRequests"] = await context.ContactAsks
                .Where(ask => ask.AccountId == accountId)
                .OrderBy(ask => ask.At)
                .Select(ask => new { ask.At, ask.IsStop })
                .ToListAsync(cancellationToken),
            ["emergencyAlerts"] = (await context.EmergencyAlerts.AsNoTracking()
                    .Where(alert => alert.AccountId == accountId)
                    .OrderBy(alert => alert.RaisedAt)
                    .ToListAsync(cancellationToken))
                .Select(alert => new
                {
                    Number = Reveal(alert.NumberContent),
                    alert.Source,
                    alert.Place,
                    alert.RaisedAt,
                    alert.State,
                    alert.IsPractice,
                    alert.ClosedAt,
                    alert.Result,
                }),
            ["questions"] = await ReadTicketsAsync(accountId, cancellationToken),
            ["officeVisits"] = (await context.OfficeVisits.AsNoTracking()
                    .Where(visit => visit.AccountId == accountId)
                    .OrderBy(visit => visit.StartsAt)
                    .ToListAsync(cancellationToken))
                .Select(visit => new
                {
                    visit.Number,
                    visit.StartsAt,
                    visit.State,
                    About = Reveal(visit.AboutContent),
                    visit.Reason,
                }),
        };

    private async Task<object> ReadTicketsAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var tickets = await context.Tickets.AsNoTracking()
            .Where(ticket => ticket.AccountId == accountId)
            .OrderBy(ticket => ticket.Number)
            .ToListAsync(cancellationToken);
        var ids = tickets.Select(ticket => ticket.Id).ToArray();
        var messages = await context.TicketMessages.AsNoTracking()
            .Where(message => ids.Contains(message.TicketId))
            .OrderBy(message => message.At)
            .ToListAsync(cancellationToken);

        return tickets.Select(ticket => new
        {
            ticket.Number,
            ticket.Kind,
            ticket.State,
            ticket.TripId,
            ticket.Complaint,
            CallNumber = Reveal(ticket.NumberContent),
            ticket.OpenedAt,
            ticket.ClosedAt,
            Messages = messages.Where(message => message.TicketId == ticket.Id).Select(message => new
            {
                message.IsFromTeam,
                Text = Reveal(message.TextContent),
                message.At,
            }),
        });
    }

    private string? Reveal(byte[]? content) => content is not { Length: > 0 } ? null : personalData.Reveal(content);
}
