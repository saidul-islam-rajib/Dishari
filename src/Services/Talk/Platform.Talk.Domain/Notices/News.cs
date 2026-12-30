using Platform.Domain;

namespace Platform.Talk.Domain.Notices;

public readonly record struct NewsId(Guid Value) : IEntityId<NewsId>
{
    public static NewsId From(Guid value) => new(value);
}

public readonly record struct SeenNewsId(Guid Value) : IEntityId<SeenNewsId>
{
    public static SeenNewsId From(Guid value) => new(value);
}

public sealed record NewsText(string Title, string Text);

public sealed class News : AggregateRoot<NewsId>
{
    public const string MainLanguage = "en";

    public News(NewsId id, NoticeGroup group, IReadOnlyDictionary<string, NewsText> texts, DateTimeOffset at, DateTimeOffset until, Guid by)
        : base(id) => (Group, Texts, At, Until, By) = (group, texts, at, until, by);

    private News()
    {
    }

    public NoticeGroup Group { get; private set; }

    public IReadOnlyDictionary<string, NewsText> Texts { get; private set; } = new Dictionary<string, NewsText>();

    public DateTimeOffset At { get; private set; }

    public DateTimeOffset Until { get; private set; }

    public Guid By { get; private set; }

    public DateTimeOffset? StoppedAt { get; private set; }

    public Guid? PushedUpTo { get; private set; }

    public bool IsPushed { get; private set; }

    public NewsText In(string language) => Texts.TryGetValue(language, out var text) ? text : Texts[MainLanguage];

    public bool IsOver(DateTimeOffset now) => StoppedAt is not null || now >= Until;

    public void Stop(DateTimeOffset now) => (StoppedAt, IsPushed) = (now, true);

    public void PushTo(Guid? lastPhone) => (PushedUpTo, IsPushed) = (lastPhone ?? PushedUpTo, lastPhone is null);
}

public sealed class SeenNews : Entity<SeenNewsId>
{
    public SeenNews(SeenNewsId id, NewsId newsId, Guid accountId)
        : base(id) => (NewsId, AccountId) = (newsId, accountId);

    private SeenNews()
    {
    }

    public NewsId NewsId { get; private set; }

    public Guid AccountId { get; private set; }
}
