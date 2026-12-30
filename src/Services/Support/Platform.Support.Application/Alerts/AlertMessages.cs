using System.Globalization;
using Platform.Application;
using Platform.Support.Application.Contacts;
using Platform.Support.Contracts.Events;
using Platform.Support.Domain.Alerts;

namespace Platform.Support.Application.Alerts;

public sealed class AnnounceAlert(IAlertStore alerts, IEventPublisher publisher) : IDomainEventHandler<AlertRaised>
{
    public async Task HandleAsync(AlertRaised domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var alert = (await alerts.FindAsync(domainEvent.AlertId, cancellationToken))!;
        await publisher.PublishAsync(
            new EmergencyAlertRaised(alert.Id.Value, alert.AccountId, alert.RaisedAt), alert.Id.Value.ToString());
    }
}

public sealed class AskForAlertMessage(IEventPublisher publisher) : IDomainEventHandler<AlertMessageWanted>
{
    public Task HandleAsync(AlertMessageWanted domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var message = domainEvent.MessageId.Value;
        return publisher.PublishAsync(new AlertMessageAsked(domainEvent.AlertId.Value, message), message.ToString());
    }
}

public sealed class AlertMessages(
    IAlertStore alerts,
    IMessageCarrier carrier,
    IMessageTexts texts,
    IPersonalData personalData,
    ISettings settings,
    StopPage stopPage,
    LocalCalendar calendar,
    TimeProvider clock)
{
    private const int NoonHour = 12;
    private const string TimeForm = "h:mm";

    public async Task SendAsync(Guid messageId, CancellationToken cancellationToken)
    {
        var message = await alerts.FindMessageAsync(new AlertMessageId(messageId), cancellationToken);

        if (message is not { State: AlertMessageState.Waiting })
        {
            return;
        }

        var alert = (await alerts.FindAsync(message.AlertId, cancellationToken))!;
        var values = await settings.ReadAsync(cancellationToken);
        var isSent = await carrier.TrySendAsync(
            values.Choice<MessageChannel>(SupportSettings.MessageWay),
            personalData.Reveal(message.NumberContent),
            Write(alert, message, values),
            values.WholeNumber(SupportSettings.AlertMessageTries),
            cancellationToken);
        message.Settle(isSent ? AlertMessageState.Sent : AlertMessageState.Failed, clock.GetUtcNow());
    }

    private string Write(EmergencyAlert alert, AlertMessage message, SettingValues values)
    {
        var place = alert.Place;
        var raised = TimeZoneInfo.ConvertTime(alert.RaisedAt, calendar.Zone);
        var time = texts.Write(
            alert.Language,
            raised.Hour < NoonHour ? MessageKeys.Morning : MessageKeys.Afternoon,
            ("clock", raised.ToString(TimeForm, CultureInfo.InvariantCulture)));
        var where = place is null
            ? texts.Write(alert.Language, MessageKeys.AlertWithoutPlace)
            : texts.Write(
                alert.Language,
                MessageKeys.AlertPlace,
                ("place", string.IsNullOrWhiteSpace(place.Words) ? place.WriteCoordinates(", ") : place.Words),
                ("link", place.LinkTo(values)));

        return texts.Write(
            alert.Language,
            alert.Source switch
            {
                AlertSource.Crash => MessageKeys.CrashAlert,
                AlertSource.Secret => MessageKeys.SecretAlert,
                _ => MessageKeys.ButtonAlert,
            },
            ("number", personalData.Reveal(alert.NumberContent)),
            ("time", time),
            ("where", where),
            ("emergency", values.Text(SupportSettings.EmergencyNumber)),
            ("stop", stopPage.Of(personalData.Reveal(message.StopContent))));
    }
}
