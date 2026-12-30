using Platform.Accounts.Contracts.Events;
using Platform.Application;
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

public sealed class LeavingConsumer(IContactStore contacts) : IEventConsumer<AccountDeleted>
{
    public Task HandleAsync(AccountDeleted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return contacts.ForgetAccountAsync(integrationEvent.AccountId, cancellationToken);
    }
}
