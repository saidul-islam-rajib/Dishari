using Platform.Domain;

namespace Platform.Support.Domain.Sharing;

public readonly record struct ShareChoiceId(Guid Value) : IEntityId<ShareChoiceId>
{
    public static ShareChoiceId From(Guid value) => new(value);
}

public sealed record ShareHours(int From, int To)
{
    public const int HoursADay = 24;

    public bool Contains(int hour) => From == To || (From < To ? hour >= From && hour < To : hour >= From || hour < To);
}

public sealed record ShareWish(bool IsOn, bool EveryRide, ShareHours Hours, IReadOnlyList<Guid> ContactIds, string Language);

public sealed class ShareChoice : AggregateRoot<ShareChoiceId>
{
    public ShareChoice(ShareChoiceId accountId, ShareWish wish, DateTimeOffset now)
        : base(accountId) => (Wish, ChosenAt) = (wish, now);

    private ShareChoice()
    {
    }

    public ShareWish Wish { get; private set; } = null!;

    public DateTimeOffset ChosenAt { get; private set; }

    public int Version { get; private set; } = 1;

    public void Change(ShareWish wish, DateTimeOffset now)
    {
        (Wish, ChosenAt) = (wish, now);
        Version++;
    }

    public bool Shares(int hour) => Wish.IsOn && (Wish.EveryRide || Wish.Hours.Contains(hour));
}

public readonly record struct ShareMessageId(Guid Value) : IEntityId<ShareMessageId>
{
    public static ShareMessageId From(Guid value) => new(value);
}

public sealed class ShareMessage : AggregateRoot<ShareMessageId>
{
    public ShareMessage(ShareMessageId id, Guid accountId, Guid tripId, Guid contactId, byte[] codeContent, string language, DateTimeOffset at)
        : base(id) =>
        (AccountId, TripId, ContactId, CodeContent, Language, At) = (accountId, tripId, contactId, codeContent, language, at);

    private ShareMessage()
    {
    }

    public Guid AccountId { get; private set; }

    public Guid TripId { get; private set; }

    public Guid ContactId { get; private set; }

    public byte[] CodeContent { get; private set; } = [];

    public string Language { get; private set; } = string.Empty;

    public DateTimeOffset At { get; private set; }

    public DateTimeOffset? SettledAt { get; private set; }

    public bool WasSent { get; private set; }

    public void Settle(bool wasSent, DateTimeOffset now) => (WasSent, SettledAt, CodeContent) = (wasSent, now, []);
}
