using Platform.Domain;
using Platform.Support.Domain.Contacts;

namespace Platform.Support.Domain.Alerts;

public enum AlertMessageState
{
    Waiting,
    Sent,
    ByPhone,
    Failed,
}

public sealed class AlertMessage : AggregateRoot<AlertMessageId>
{
    public AlertMessage(AlertMessageId id, EmergencyAlertId alertId, EmergencyContact contact)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(contact);
        AlertId = alertId;
        ContactId = contact.Id;
        Name = contact.Name;
        NumberContent = contact.NumberContent;
        StopContent = contact.StopContent;
    }

    private AlertMessage()
    {
    }

    public EmergencyAlertId AlertId { get; private set; }

    public EmergencyContactId ContactId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public byte[] NumberContent { get; private set; } = [];

    public byte[] StopContent { get; private set; } = [];

    public AlertMessageState State { get; private set; }

    public DateTimeOffset? SettledAt { get; private set; }

    public void Want(Guid eventId, DateTimeOffset now) => Raise(new AlertMessageWanted(eventId, now, AlertId, Id));

    public void Settle(AlertMessageState state, DateTimeOffset now)
    {
        if (State is AlertMessageState.Waiting or AlertMessageState.Failed)
        {
            State = state;
            SettledAt = now;
        }
    }
}
