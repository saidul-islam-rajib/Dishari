using Platform.Domain;
using Platform.Support.Domain.Alerts;

namespace Platform.Support.Domain.Safety;

public readonly record struct SafetyQuestionId(Guid Value) : IEntityId<SafetyQuestionId>
{
    public static SafetyQuestionId From(Guid value) => new(value);
}

public enum SafetyReason
{
    LongStop,
    OtherRoad,
}

public enum SafetyAnswer
{
    Okay,
    NotOkay,
}

public sealed record SafetyCause(Guid Number, Guid TripId, SafetyReason Reason, AlertPlace Place);

public sealed class SafetyQuestion : AggregateRoot<SafetyQuestionId>
{
    public SafetyQuestion(SafetyQuestionId id, Guid accountId, bool isCustomer, SafetyCause cause, DateTimeOffset now)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(cause);
        (AccountId, IsCustomer, AskedAt) = (accountId, isCustomer, now);
        (Number, TripId, Reason, Place) = (cause.Number, cause.TripId, cause.Reason, cause.Place);
    }

    private SafetyQuestion()
    {
    }

    public Guid Number { get; private set; }

    public Guid TripId { get; private set; }

    public Guid AccountId { get; private set; }

    public bool IsCustomer { get; private set; }

    public SafetyReason Reason { get; private set; }

    public AlertPlace Place { get; private set; } = null!;

    public byte[]? NumberContent { get; private set; }

    public DateTimeOffset AskedAt { get; private set; }

    public DateTimeOffset? SeenAt { get; private set; }

    public SafetyAnswer? Answer { get; private set; }

    public DateTimeOffset? AnsweredAt { get; private set; }

    public bool IsSettled { get; private set; }

    public bool IsClosed { get; private set; }

    public int Version { get; private set; } = 1;

    public void See(byte[] numberContent, DateTimeOffset now)
    {
        if (SeenAt is null)
        {
            NumberContent = numberContent;
            SeenAt = now;
            Version++;
        }
    }

    public void Reply(SafetyAnswer answer, byte[] numberContent, DateTimeOffset now)
    {
        See(numberContent, now);
        Answer = answer;
        AnsweredAt = now;
        IsSettled = true;
        Version++;
    }

    public void Settle()
    {
        IsSettled = true;
        Version++;
    }

    public void Close()
    {
        IsClosed = true;
        Settle();
    }

    public EmergencyAlert RaiseAlert(byte[] noNumber, string language, Guid eventId, DateTimeOffset now) =>
        new(new EmergencyAlertId(Id.Value), AccountId, NumberContent ?? noNumber, new AlertCause(AlertSource.Ride, Place, language, AskedAt), eventId, now);
}
