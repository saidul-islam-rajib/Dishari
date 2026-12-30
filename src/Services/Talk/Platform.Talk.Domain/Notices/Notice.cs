using Platform.Domain;

namespace Platform.Talk.Domain.Notices;

public readonly record struct NoticeId(Guid Value) : IEntityId<NoticeId>
{
    public static NoticeId From(Guid value) => new(value);
}

public readonly record struct NoticeWishId(Guid Value) : IEntityId<NoticeWishId>
{
    public static NoticeWishId From(Guid value) => new(value);
}

public readonly record struct PushPhoneId(Guid Value) : IEntityId<PushPhoneId>
{
    public static PushPhoneId From(Guid value) => new(value);
}

public readonly record struct LockScreenId(Guid Value) : IEntityId<LockScreenId>
{
    public static LockScreenId From(Guid value) => new(value);
}

public enum NoticeGroup
{
    Important,
    Trips,
    Updates,
    Support,
    Offers,
}

public enum PushState
{
    Waiting,
    Sent,
    Late,
    NoPhone,
}

public enum PhoneSystem
{
    Android,
    Iphone,
}

public static class NoticeErrorCodes
{
    public const string LockScreenOff = "notices.lock_screen_off";
    public const string NoRide = "notices.no_ride";
    public const string UnknownNews = "notices.unknown_news";
    public const string NewsOver = "notices.news_over";
}

public sealed class Notice : AggregateRoot<NoticeId>
{
    public Notice(NoticeId id, Guid accountId, string kind, NoticeGroup group, Guid subjectId, bool isOnlyPushed, DateTimeOffset dueAt)
        : base(id) => (AccountId, Kind, Group, SubjectId, IsOnlyPushed, DueAt) = (accountId, kind, group, subjectId, isOnlyPushed, dueAt);

    private Notice()
    {
    }

    public Guid AccountId { get; private set; }

    public string Kind { get; private set; } = string.Empty;

    public NoticeGroup Group { get; private set; }

    public Guid SubjectId { get; private set; }

    public bool IsOnlyPushed { get; private set; }

    public DateTimeOffset DueAt { get; private set; }

    public DateTimeOffset? ReadAt { get; private set; }

    public PushState Push { get; private set; }

    public void Read(DateTimeOffset now) => ReadAt ??= now;

    public void Move(DateTimeOffset dueAt) => DueAt = dueAt;

    public void Settle(PushState state) => Push = state;
}

public sealed class NoticeWish : AggregateRoot<NoticeWishId>
{
    public NoticeWish(NoticeWishId id)
        : base(id)
    {
    }

    private NoticeWish()
    {
    }

    public bool WantsOffers { get; private set; } = true;

    public bool WantsLockScreen { get; private set; } = true;

    public void Choose(bool wantsOffers, bool wantsLockScreen) => (WantsOffers, WantsLockScreen) = (wantsOffers, wantsLockScreen);
}

public sealed class PushPhone : AggregateRoot<PushPhoneId>
{
    public PushPhone(PushPhoneId id, byte[] addressIndex)
        : base(id) => AddressIndex = addressIndex;

    private PushPhone()
    {
    }

    public Guid AccountId { get; private set; }

    public PhoneSystem System { get; private set; }

    public byte[] AddressContent { get; private set; } = [];

    public byte[] AddressIndex { get; private set; } = [];

    public string Language { get; private set; } = string.Empty;

    public DateTimeOffset SeenAt { get; private set; }

    public void Belong(Guid accountId, PhoneSystem system, byte[] addressContent, string language, DateTimeOffset now) =>
        (AccountId, System, AddressContent, Language, SeenAt) = (accountId, system, addressContent, language, now);
}

public enum LockScreenStep
{
    Searching,
    Coming,
    RiderHere,
    Riding,
    Over,
}

public sealed class LockScreen : AggregateRoot<LockScreenId>
{
    public LockScreen(LockScreenId id, Guid rideId, Guid accountId, LockScreenStep step)
        : base(id) => (RideId, AccountId, Step) = (rideId, accountId, step);

    private LockScreen()
    {
    }

    public Guid RideId { get; private set; }

    public Guid AccountId { get; private set; }

    public PhoneSystem System { get; private set; }

    public byte[] AddressContent { get; private set; } = [];

    public LockScreenStep Step { get; private set; }

    public DateTimeOffset? ArrivesAt { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }

    public bool IsWaiting { get; private set; }

    public void Belong(PhoneSystem system, byte[] addressContent)
    {
        (System, AddressContent) = (system, addressContent);

        if (Step == LockScreenStep.Over)
        {
            (Step, IsWaiting) = (LockScreenStep.Coming, false);
        }
    }

    public bool Show(LockScreenStep step, DateTimeOffset? arrivesAt, DateTimeOffset at)
    {
        if (at < ChangedAt || step < Step)
        {
            return false;
        }

        (Step, ArrivesAt, ChangedAt, IsWaiting) = (step, arrivesAt, at, true);
        return true;
    }

    public void SearchAgain(DateTimeOffset at)
    {
        if (at >= ChangedAt && Step != LockScreenStep.Over)
        {
            (Step, ArrivesAt, ChangedAt, IsWaiting) = (LockScreenStep.Searching, null, at, true);
        }
    }

    public void Hide() => (Step, ArrivesAt, IsWaiting) = (LockScreenStep.Over, null, true);

    public void Settle() => IsWaiting = false;
}
