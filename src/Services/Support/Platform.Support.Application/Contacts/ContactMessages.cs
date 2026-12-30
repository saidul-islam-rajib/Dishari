using Platform.Application;
using Platform.Support.Contracts.Events;
using Platform.Support.Domain.Contacts;

namespace Platform.Support.Application.Contacts;

public sealed record StopPage(string Address)
{
    public string Of(string key) => $"{Address}#{key}";
}

public static class MessageKeys
{
    public const string ContactCode = "message.contact_code";
    public const string ButtonAlert = "message.button_alert";
    public const string CrashAlert = "message.crash_alert";
    public const string SecretAlert = "message.secret_alert";
    public const string DutyWarning = "message.duty_warning";
    public const string PracticeWarning = "message.practice_warning";
    public const string SharedRide = "message.shared_ride";
    public const string AlertPlace = "message.alert_place";
    public const string Morning = "clock.am";
    public const string Afternoon = "clock.pm";
    public const string AlertWithoutPlace = "message.alert_without_place";
}

public sealed class AskForContactCode(IEventPublisher publisher) : IDomainEventHandler<ContactCodeWanted>
{
    public Task HandleAsync(ContactCodeWanted domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var contact = domainEvent.ContactId.Value;
        return publisher.PublishAsync(new ContactCodeAsked(contact, domainEvent.OccurredAt), contact.ToString());
    }
}

public sealed class ContactMessages(
    IContactStore contacts,
    IEnumerable<IMessageSender> senders,
    IMessageTexts texts,
    IPersonalData personalData,
    ISettings settings,
    StopPage stopPage,
    TimeProvider clock)
{
    public async Task SendCodeAsync(Guid contactId, CancellationToken cancellationToken)
    {
        var contact = await contacts.FindAsync(new EmergencyContactId(contactId), cancellationToken);

        if (contact?.HasOpenCode(clock.GetUtcNow()) != true)
        {
            return;
        }

        var values = await settings.ReadAsync(cancellationToken);
        var way = values.Choice<MessageChannel>(SupportSettings.MessageWay);
        await senders.Single(sender => sender.Channel == way).SendAsync(
            personalData.Reveal(contact.NumberContent),
            texts.Write(
                contact.Language,
                MessageKeys.ContactCode,
                ("number", personalData.Reveal(contact.AskedByContent)),
                ("code", personalData.Reveal(contact.CodeContent)),
                ("link", stopPage.Of(personalData.Reveal(contact.StopContent)))),
            cancellationToken);
    }
}
