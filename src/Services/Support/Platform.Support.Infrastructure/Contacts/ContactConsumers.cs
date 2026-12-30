using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Support.Application.Alerts;
using Platform.Support.Application.Contacts;
using Platform.Support.Application.Offices;
using Platform.Support.Application.Safety;
using Platform.Support.Application.Sharing;
using Platform.Support.Application.Tickets;
using Platform.Support.Contracts.Events;
using Platform.Support.Domain.Alerts;

namespace Platform.Support.Infrastructure.Contacts;

public sealed class ContactCodeConsumer(ContactMessages messages) : IEventConsumer<ContactCodeAsked>
{
    public Task HandleAsync(ContactCodeAsked integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return messages.SendCodeAsync(integrationEvent.ContactId, cancellationToken);
    }
}

public sealed class LeavingConsumer(IContactStore contacts, IAlertStore alerts, IDutyStore duty, ITicketStore tickets, IOfficeStore offices, IShareChoiceStore sharing, ISafetyStore safety)
    : IEventConsumer<AccountDeleted>
{
    public async Task HandleAsync(AccountDeleted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        await contacts.ForgetAccountAsync(integrationEvent.AccountId, cancellationToken);
        await alerts.ForgetAccountAsync(integrationEvent.AccountId, cancellationToken);
        await tickets.ForgetAccountAsync(integrationEvent.AccountId, cancellationToken);
        await offices.ForgetAccountAsync(integrationEvent.AccountId, cancellationToken);
        await safety.ForgetAccountAsync(integrationEvent.AccountId, cancellationToken);
        await sharing.ForgetAccountAsync(integrationEvent.AccountId, cancellationToken);

        if (await duty.FindAsync(new DutyMemberId(integrationEvent.AccountId), cancellationToken) is { } member)
        {
            duty.Remove(member);
        }
    }
}
