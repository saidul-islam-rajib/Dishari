using Platform.Domain;
using Platform.Support.Domain.Contacts;

namespace Platform.Support.Domain.Alerts;

public readonly record struct EmergencyAlertId(Guid Value) : IEntityId<EmergencyAlertId>
{
    public static EmergencyAlertId From(Guid value) => new(value);
}

public readonly record struct AlertMessageId(Guid Value) : IEntityId<AlertMessageId>
{
    public static AlertMessageId From(Guid value) => new(value);
}

public static class AlertErrorCodes
{
    public const string Unknown = "alerts.unknown";
    public const string TooMany = "alerts.too_many";
}

public enum AlertSource
{
    Button,
    Crash,
}

public enum AlertState
{
    Open,
    Closed,
}

public sealed record AlertPlace(
    double Latitude, double Longitude, double AccuracyMetres, DateTimeOffset At, double? Direction, string? Words);

public sealed record AlertCause(AlertSource Source, AlertPlace? Place, string Language, DateTimeOffset RaisedAt);

public sealed record AlertRaised(Guid EventId, DateTimeOffset OccurredAt, EmergencyAlertId AlertId)
    : DomainEvent(EventId, OccurredAt);

public sealed record AlertMessageWanted(Guid EventId, DateTimeOffset OccurredAt, EmergencyAlertId AlertId, AlertMessageId MessageId)
    : DomainEvent(EventId, OccurredAt);

public sealed class EmergencyAlert : AggregateRoot<EmergencyAlertId>
{
    public EmergencyAlert(
        EmergencyAlertId id, Guid accountId, byte[] numberContent, AlertCause cause, Guid eventId, DateTimeOffset now)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(cause);
        AccountId = accountId;
        NumberContent = numberContent;
        Source = cause.Source;
        Place = cause.Place;
        Language = cause.Language;
        RaisedAt = cause.RaisedAt < now ? cause.RaisedAt : now;
        ReceivedAt = now;
        Raise(new AlertRaised(eventId, now, id));
    }

    private EmergencyAlert()
    {
    }

    public Guid AccountId { get; private set; }

    public byte[] NumberContent { get; private set; } = [];

    public AlertSource Source { get; private set; }

    public AlertPlace? Place { get; private set; }

    public string Language { get; private set; } = string.Empty;

    public DateTimeOffset RaisedAt { get; private set; }

    public DateTimeOffset ReceivedAt { get; private set; }

    public AlertState State { get; private set; }

    public bool HasLeft { get; private set; }

    public void Leave() => HasLeft = true;
}
