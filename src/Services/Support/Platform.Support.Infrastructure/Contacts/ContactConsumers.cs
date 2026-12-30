using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Support.Application.Alerts;
using Platform.Support.Application.Contacts;
using Platform.Support.Contracts.Events;

namespace Platform.Support.Infrastructure.Contacts;

public sealed class ContactCodeConsumer(ContactMessages messages) : IEventConsumer<ContactCodeAsked>
{
    public Task HandleAsync(ContactCodeAsked integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return messages.SendCodeAsync(integrationEvent.ContactId, cancellationToken);
    }
}

public sealed class LeavingConsumer(IContactStore contacts, IAlertStore alerts) : IEventConsumer<AccountDeleted>
{
    public async Task HandleAsync(AccountDeleted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        await contacts.ForgetAccountAsync(integrationEvent.AccountId, cancellationToken);
        await alerts.ForgetAccountAsync(integrationEvent.AccountId, cancellationToken);
    }
}
