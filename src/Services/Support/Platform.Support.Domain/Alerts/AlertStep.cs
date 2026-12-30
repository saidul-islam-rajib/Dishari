using Platform.Domain;
using Platform.Support.Domain.Contacts;

namespace Platform.Support.Domain.Alerts;

public readonly record struct AlertStepId(Guid Value) : IEntityId<AlertStepId>
{
    public static AlertStepId From(Guid value) => new(value);
}

public enum AlertStepKind
{
    Taken,
    TakenOver,
    WarnedAgain,
    CalledRider,
    CalledContact,
    CalledEmergency,
    Closed,
}

public enum AlertResult
{
    Helped,
    FalseAlarm,
    PassedOn,
    NotReached,
}

public sealed class AlertStep : AggregateRoot<AlertStepId>
{
    public AlertStep(
        AlertStepId id, EmergencyAlertId alertId, AlertStepKind kind, Guid? by, DateTimeOffset at, EmergencyContactId? contactId = null)
        : base(id)
    {
        AlertId = alertId;
        Kind = kind;
        By = by;
        At = at;
        ContactId = contactId;
    }

    private AlertStep()
    {
    }

    public EmergencyAlertId AlertId { get; private set; }

    public AlertStepKind Kind { get; private set; }

    public Guid? By { get; private set; }

    public DateTimeOffset At { get; private set; }

    public EmergencyContactId? ContactId { get; private set; }
}
