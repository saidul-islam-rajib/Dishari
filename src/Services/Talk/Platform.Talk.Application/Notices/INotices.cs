using Platform.Talk.Domain.Notices;

namespace Platform.Talk.Application.Notices;

public enum NoticeNeed
{
    Nothing,
    Ride,
    Ringing,
}

public sealed record NoticeKind(string Key, NoticeGroup Group, TimeSpan GoodFor, NoticeNeed Needs = NoticeNeed.Nothing, bool IsLoud = false, bool IsOnlyPushed = false);

public interface INoticeKinds
{
    IReadOnlyList<NoticeKind> All { get; }

    NoticeKind Find(string key);
}

public static class NoticeKeys
{
    public const string Filmed = "trip.filmed";
    public const string Accepted = "trip.accepted";
    public const string AlmostThere = "trip.almost_there";
    public const string RiderHere = "trip.rider_here";
    public const string RiderLeft = "trip.rider_left";
    public const string RouteChanged = "trip.route_changed";
    public const string Cancelled = "trip.cancelled";
    public const string Finished = "trip.finished";
    public const string IsAllOkay = "trip.is_all_okay";
    public const string Ringing = "call.ringing";
    public const string Missed = "call.missed";
    public const string Message = "chat.message";
    public const string Answered = "support.answered";

    public static string TitleOf(string kind) => $"notice.{kind}.title";

    public static string TextOf(string kind) => $"notice.{kind}.text";
}

public interface INoticeStore
{
    Task LockAsync(Guid id, CancellationToken cancellationToken);

    Task<Notice?> FindAsync(NoticeId id, CancellationToken cancellationToken);

    Task<Notice?> FindLastAsync(Guid accountId, string kind, Guid subjectId, CancellationToken cancellationToken);

    Task<IReadOnlyList<NoticeId>> ListDueAsync(DateTimeOffset now, int most, CancellationToken cancellationToken);

    Task<IReadOnlyList<Notice>> ListAsync(Guid accountId, NoticeGroup? group, DateTimeOffset before, int most, CancellationToken cancellationToken);

    Task<IReadOnlyList<Notice>> ListUnreadAsync(Guid accountId, NoticeGroup? group, IReadOnlyCollection<Guid>? ids, DateTimeOffset now, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<NoticeGroup, int>> CountUnreadAsync(Guid accountId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<NoticeWish?> FindWishAsync(Guid accountId, CancellationToken cancellationToken);

    Task<bool> IsRideRunningAsync(Guid rideId, Guid accountId, CancellationToken cancellationToken);

    void Add(Notice notice);

    void Add(NoticeWish wish);

    void Remove(Notice notice);
}

public interface IRidePeople
{
    Task<Guid?> FindCustomerAsync(Guid rideId, Guid riderId, CancellationToken cancellationToken);
}

public interface INewsStore
{
    Task<News?> FindAsync(NewsId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<News>> ListOpenAsync(NoticeGroup? group, DateTimeOffset now, CancellationToken cancellationToken);

    Task<IReadOnlyList<News>> ListAllAsync(int most, CancellationToken cancellationToken);

    Task<IReadOnlySet<NewsId>> ListSeenAsync(Guid accountId, IReadOnlyCollection<NewsId> news, CancellationToken cancellationToken);

    Task<NewsId?> FindUnpushedAsync(DateTimeOffset now, CancellationToken cancellationToken);

    void Add(News news);

    void Add(SeenNews seen);
}

public interface IPhoneBook
{
    Task<PushPhone?> FindAsync(byte[] addressIndex, CancellationToken cancellationToken);

    Task<IReadOnlyList<PushPhone>> ListAsync(Guid accountId, CancellationToken cancellationToken);

    Task<IReadOnlyList<PushPhone>> ListAfterAsync(Guid? last, bool onlyWithOffers, int most, CancellationToken cancellationToken);

    Task<LockScreen?> FindScreenAsync(Guid rideId, Guid accountId, CancellationToken cancellationToken);

    Task<LockScreen?> FindScreenAsync(LockScreenId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<LockScreen>> ListScreensAsync(Guid rideId, CancellationToken cancellationToken);

    Task<IReadOnlyList<LockScreen>> ListOwnScreensAsync(Guid accountId, CancellationToken cancellationToken);

    Task<IReadOnlyList<LockScreenId>> ListWaitingScreensAsync(int most, CancellationToken cancellationToken);

    void Add(PushPhone phone);

    void Add(LockScreen screen);

    void Remove(PushPhone phone);

    void Remove(LockScreen screen);
}

public enum PushAnswer
{
    Arrived,
    PhoneGone,
    TryAgain,
}

public sealed record ScreenNews(Guid RideId, LockScreenStep Step, DateTimeOffset? ArrivesAt);

public sealed record PushMessage(PhoneSystem System, string Address, Guid Number, string Kind, string? Title, string? Text, bool IsLoud, ScreenNews? Screen = null);

public interface IPushCompany
{
    Task<PushAnswer> SendAsync(PushMessage message, CancellationToken cancellationToken);
}
