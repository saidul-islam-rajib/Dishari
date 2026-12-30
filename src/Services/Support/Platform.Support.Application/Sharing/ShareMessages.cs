using Platform.Application;
using Platform.Support.Application.Contacts;
using Platform.Support.Contracts.Events;
using Platform.Support.Domain.Contacts;
using Platform.Support.Domain.Sharing;

namespace Platform.Support.Application.Sharing;

public sealed record RidePage(string Address)
{
    public string Of(string code) => $"{Address}#{code}";
}

public sealed class ShareMessages(
    IShareChoiceStore choices,
    IContactStore contacts,
    IEventPublisher publisher,
    IPersonalData personalData,
    LocalCalendar calendar,
    TimeProvider clock)
{
    public async Task ShareAsync(Guid tripId, Guid customerId, DateTimeOffset startedAt, CancellationToken cancellationToken)
    {
        await contacts.LockAsync(customerId, cancellationToken);

        if (await choices.FindAsync(customerId, cancellationToken) is not { } choice
            || !choice.Shares(TimeZoneInfo.ConvertTime(startedAt, calendar.Zone).Hour)
            || await choices.HasMessagesAsync(tripId, cancellationToken))
        {
            return;
        }

        foreach (var contact in (await contacts.ListAsync(customerId, cancellationToken))
            .Where(contact => contact.State == ContactState.Agreed && choice.Wish.ContactIds.Contains(contact.Id.Value)))
        {
            var code = LinkCode.Create();
            var message = new ShareMessage(
                new ShareMessageId(Guid.CreateVersion7()),
                customerId,
                tripId,
                contact.Id.Value,
                personalData.Protect(code),
                choice.Wish.Language,
                clock.GetUtcNow());
            choices.Add(message);
            await publisher.PublishAsync(
                new TripShareWanted(message.Id.Value, tripId, customerId, Convert.ToBase64String(LinkCode.Hash(code)), message.At),
                tripId.ToString());
            await publisher.PublishAsync(new ShareMessageAsked(message.Id.Value), message.Id.Value.ToString());
        }
    }
}

public sealed class ShareSender(
    IShareChoiceStore choices,
    IContactStore contacts,
    IMessageCarrier carrier,
    IMessageTexts texts,
    IPersonalData personalData,
    ISettings settings,
    RidePage page,
    StopPage stopPage,
    TimeProvider clock)
{
    public async Task SendAsync(Guid messageId, CancellationToken cancellationToken)
    {
        if (await choices.FindMessageAsync(new ShareMessageId(messageId), cancellationToken) is not { SettledAt: null } message)
        {
            return;
        }

        var values = await settings.ReadAsync(cancellationToken);
        var contact = await contacts.FindAsync(new EmergencyContactId(message.ContactId), cancellationToken);
        var wasSent = contact?.State == ContactState.Agreed && await carrier.TrySendAsync(
            values.Choice<MessageChannel>(SupportSettings.MessageWay),
            personalData.Reveal(contact.NumberContent),
            texts.Write(
                message.Language,
                MessageKeys.SharedRide,
                ("number", personalData.Reveal(contact.AskedByContent)),
                ("link", page.Of(personalData.Reveal(message.CodeContent))),
                ("stop", stopPage.Of(personalData.Reveal(contact.StopContent)))),
            values.WholeNumber(SupportSettings.AlertMessageTries),
            cancellationToken);
        message.Settle(wasSent, clock.GetUtcNow());
    }
}
