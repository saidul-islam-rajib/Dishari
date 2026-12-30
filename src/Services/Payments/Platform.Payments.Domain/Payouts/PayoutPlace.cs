using Platform.Domain;

namespace Platform.Payments.Domain.Payouts;

public readonly record struct PayoutPlaceId(Guid Value) : IEntityId<PayoutPlaceId>
{
    public static PayoutPlaceId From(Guid value) => new(value);
}

public enum PlaceEnd
{
    Replaced,
    Removed,
    Refused,
    Closed,
}

public sealed class PayoutPlace : AggregateRoot<PayoutPlaceId>
{
    public PayoutPlace(
        PayoutPlaceId id,
        Guid accountId,
        string way,
        byte[] content,
        byte[] numberIndex,
        string lastDigits,
        DateTimeOffset now,
        DateTimeOffset usableAt)
        : base(id) =>
        (AccountId, Way, Content, NumberIndex, LastDigits, AddedAt, UsableAt) =
            (accountId, way, content, numberIndex, lastDigits, now, usableAt);

    private PayoutPlace()
    {
    }

    public Guid AccountId { get; private set; }

    public string Way { get; private set; } = string.Empty;

    public byte[] Content { get; private set; } = [];

    public byte[] NumberIndex { get; private set; } = [];

    public string LastDigits { get; private set; } = string.Empty;

    public DateTimeOffset AddedAt { get; private set; }

    public DateTimeOffset UsableAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public PlaceEnd? Ending { get; private set; }

    public bool IsUsable(DateTimeOffset now) => EndedAt is null && UsableAt <= now;

    public void End(PlaceEnd reason, DateTimeOffset now)
    {
        if (EndedAt is null)
        {
            (EndedAt, Ending, Content, NumberIndex) = (now, reason, [], []);
        }
    }
}
