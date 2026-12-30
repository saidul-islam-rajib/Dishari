using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Platform.Application;
using Platform.Persistence;
using Platform.Talk.Application;
using Platform.Talk.Application.Notices;
using Platform.Talk.Domain.Notices;
using Platform.Talk.Infrastructure.Persistence;

namespace Platform.Talk.Infrastructure.Notices;

public sealed class NoticeOptions
{
    public const string Section = "Notices";

    public bool Pretend { get; set; }

    [Range(1, 10000)]
    public int PretendInboxSize { get; set; }

    [Required]
    public TimeSpan? LookEvery { get; set; }
}

public sealed class NoticeKindFile : INoticeKinds
{
    private const string Resource = "notice-kinds.json";

    private static readonly JsonSerializerOptions _format = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly Dictionary<string, NoticeKind> _kinds;

    public NoticeKindFile()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource)!;
        All = JsonSerializer.Deserialize<NoticeKind[]>(stream, _format)!;
        _kinds = All.ToDictionary(kind => kind.Key);
    }

    public IReadOnlyList<NoticeKind> All { get; }

    public NoticeKind Find(string key) => _kinds[key];
}

public sealed class NoticeWatch(IServiceScopeFactory scopes, NoticeOptions options, TimeProvider clock, ILogger<NoticeWatch> logger)
    : RepeatedWork(scopes, options.LookEvery!.Value, clock, logger)
{
    protected override Task WorkAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.GetRequiredService<PushWork>().RunAsync(cancellationToken);
    }
}

public sealed class NoPushCompany : IPushCompany
{
    public Task<PushAnswer> SendAsync(PushMessage message, CancellationToken cancellationToken) => Task.FromResult(PushAnswer.TryAgain);
}

public sealed class PretendPushCompany(NoticeOptions options) : IPushCompany
{
    private readonly ConcurrentQueue<PushMessage> _messages = new();

    public IReadOnlyList<PushMessage> Messages => [.. _messages];

    public Task<PushAnswer> SendAsync(PushMessage message, CancellationToken cancellationToken)
    {
        _messages.Enqueue(message);

        while (_messages.Count > options.PretendInboxSize)
        {
            _messages.TryDequeue(out _);
        }

        return Task.FromResult(PushAnswer.Arrived);
    }
}

public sealed class NoticeStore(TalkContext context) : INoticeStore
{
    public Task LockAsync(Guid id, CancellationToken cancellationToken) => context.LockAsync(id, cancellationToken);

    public Task<Notice?> FindAsync(NoticeId id, CancellationToken cancellationToken) =>
        context.Notices.SingleOrDefaultAsync(notice => notice.Id == id, cancellationToken);

    public Task<Notice?> FindLastAsync(Guid accountId, string kind, Guid subjectId, CancellationToken cancellationToken) =>
        context.Notices.Where(notice => notice.AccountId == accountId && notice.Kind == kind && notice.SubjectId == subjectId)
            .OrderByDescending(notice => notice.DueAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<NoticeId>> ListDueAsync(DateTimeOffset now, int most, CancellationToken cancellationToken) =>
        await context.Notices.Where(notice => notice.Push == PushState.Waiting && notice.DueAt <= now)
            .OrderBy(notice => notice.DueAt)
            .Take(most)
            .Select(notice => notice.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Notice>> ListAsync(
        Guid accountId, NoticeGroup? group, DateTimeOffset before, int most, CancellationToken cancellationToken) =>
        await Of(accountId, group).AsNoTracking()
            .Where(notice => notice.DueAt < before)
            .OrderByDescending(notice => notice.DueAt)
            .Take(most)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Notice>> ListUnreadAsync(
        Guid accountId, NoticeGroup? group, IReadOnlyCollection<Guid>? ids, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var unread = Of(accountId, group).Where(notice => notice.ReadAt == null && notice.DueAt <= now);
        var chosen = ids?.Select(id => new NoticeId(id)).ToList();
        return await (chosen is null ? unread : unread.Where(notice => chosen.Contains(notice.Id))).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<NoticeGroup, int>> CountUnreadAsync(Guid accountId, DateTimeOffset now, CancellationToken cancellationToken) =>
        await Of(accountId, null).Where(notice => notice.ReadAt == null && notice.DueAt <= now)
            .GroupBy(notice => notice.Group)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Key, group => group.Count, cancellationToken);

    public Task<NoticeWish?> FindWishAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var id = new NoticeWishId(accountId);
        return context.NoticeWishes.SingleOrDefaultAsync(wish => wish.Id == id, cancellationToken);
    }

    public Task<bool> IsRideRunningAsync(Guid rideId, Guid accountId, CancellationToken cancellationToken) =>
        context.Chats.AnyAsync(chat => chat.ActiveSubjectId == rideId && (chat.CustomerId == accountId || chat.RiderId == accountId), cancellationToken);

    public void Add(Notice notice) => context.Notices.Add(notice);

    public void Add(NoticeWish wish) => context.NoticeWishes.Add(wish);

    public void Remove(Notice notice) => context.Notices.Remove(notice);

    private IQueryable<Notice> Of(Guid accountId, NoticeGroup? group) => context.Notices
        .Where(notice => notice.AccountId == accountId && !notice.IsOnlyPushed && (group == null || notice.Group == group));
}

public sealed class NewsStore(TalkContext context) : INewsStore
{
    public Task<News?> FindAsync(NewsId id, CancellationToken cancellationToken) =>
        context.News.SingleOrDefaultAsync(news => news.Id == id, cancellationToken);

    public async Task<IReadOnlyList<News>> ListOpenAsync(NoticeGroup? group, DateTimeOffset now, CancellationToken cancellationToken) =>
        await Open(now).AsNoTracking().Where(news => group == null || news.Group == group)
            .OrderByDescending(news => news.At).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<News>> ListAllAsync(int most, CancellationToken cancellationToken) =>
        await context.News.AsNoTracking().OrderByDescending(news => news.At).Take(most).ToListAsync(cancellationToken);

    public async Task<IReadOnlySet<NewsId>> ListSeenAsync(Guid accountId, IReadOnlyCollection<NewsId> news, CancellationToken cancellationToken) =>
        await context.SeenNews.Where(seen => seen.AccountId == accountId && news.Contains(seen.NewsId))
            .Select(seen => seen.NewsId).ToHashSetAsync(cancellationToken);

    public async Task<NewsId?> FindUnpushedAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        (await Open(now).AsNoTracking().Where(news => !news.IsPushed).OrderBy(news => news.At).FirstOrDefaultAsync(cancellationToken))?.Id;

    public void Add(News news) => context.News.Add(news);

    public void Add(SeenNews seen) => context.SeenNews.Add(seen);

    private IQueryable<News> Open(DateTimeOffset now) => context.News.Where(news => news.StoppedAt == null && news.Until > now);
}

public sealed class PhoneBook(TalkContext context) : IPhoneBook
{
    public Task<PushPhone?> FindAsync(byte[] addressIndex, CancellationToken cancellationToken) =>
        context.PushPhones.SingleOrDefaultAsync(phone => phone.AddressIndex == addressIndex, cancellationToken);

    public async Task<IReadOnlyList<PushPhone>> ListAsync(Guid accountId, CancellationToken cancellationToken) =>
        await context.PushPhones.Where(phone => phone.AccountId == accountId).OrderBy(phone => phone.Id).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PushPhone>> ListAfterAsync(Guid? last, bool onlyWithOffers, int most, CancellationToken cancellationToken) =>
        await context.PushPhones
            .FromSql($"select *, xmin from push_phones where {last}::uuid is null or id > {last}::uuid")
            .Where(phone => !onlyWithOffers || !context.NoticeWishes.Any(wish => (Guid)(object)wish.Id == phone.AccountId && !wish.WantsOffers))
            .OrderBy(phone => phone.Id)
            .Take(most)
            .ToListAsync(cancellationToken);

    public Task<LockScreen?> FindScreenAsync(Guid rideId, Guid accountId, CancellationToken cancellationToken) =>
        context.LockScreens.SingleOrDefaultAsync(screen => screen.RideId == rideId && screen.AccountId == accountId, cancellationToken);

    public Task<LockScreen?> FindScreenAsync(LockScreenId id, CancellationToken cancellationToken) =>
        context.LockScreens.SingleOrDefaultAsync(screen => screen.Id == id, cancellationToken);

    public async Task<IReadOnlyList<LockScreen>> ListScreensAsync(Guid rideId, CancellationToken cancellationToken) =>
        await context.LockScreens.Where(screen => screen.RideId == rideId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<LockScreen>> ListOwnScreensAsync(Guid accountId, CancellationToken cancellationToken) =>
        await context.LockScreens.Where(screen => screen.AccountId == accountId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<LockScreenId>> ListWaitingScreensAsync(int most, CancellationToken cancellationToken) =>
        await context.LockScreens.Where(screen => screen.IsWaiting).OrderBy(screen => screen.ChangedAt)
            .Take(most).Select(screen => screen.Id).ToListAsync(cancellationToken);

    public void Add(PushPhone phone) => context.PushPhones.Add(phone);

    public void Add(LockScreen screen) => context.LockScreens.Add(screen);

    public void Remove(PushPhone phone) => context.PushPhones.Remove(phone);

    public void Remove(LockScreen screen) => context.LockScreens.Remove(screen);
}

internal sealed class NoticeCleaner(TalkContext context, ISettings settings, TimeProvider clock) : ICleaner
{
    public async Task CleanAsync(CancellationToken cancellationToken)
    {
        var values = await settings.ReadAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var old = now.AddDays(-values.WholeNumber(TalkSettings.NoticeKeepDays));
        var pushed = now.AddDays(-1);
        var silent = now.AddDays(-values.WholeNumber(TalkSettings.PhoneKeepDays));
        await context.Notices.Where(notice => notice.DueAt < old || (notice.IsOnlyPushed && notice.DueAt < pushed)).ExecuteDeleteAsync(cancellationToken);
        await context.News.Where(news => news.Until < old).ExecuteDeleteAsync(cancellationToken);
        await context.PushPhones.Where(phone => phone.SeenAt < silent).ExecuteDeleteAsync(cancellationToken);
        await context.LockScreens
            .Where(screen => screen.ChangedAt < pushed
                && !context.Chats.Any(chat => chat.ActiveSubjectId == screen.RideId))
            .ExecuteDeleteAsync(cancellationToken);
    }
}

internal sealed class NoticeMapping : IEntityTypeConfiguration<Notice>
{
    public void Configure(EntityTypeBuilder<Notice> builder)
    {
        builder.Property(notice => notice.Group).HasConversion<string>();
        builder.Property(notice => notice.Push).HasConversion<string>();
        builder.HasIndex(notice => new { notice.AccountId, notice.DueAt });
        builder.HasIndex(notice => notice.DueAt).HasFilter("push = 'Waiting'");
    }
}

internal sealed class PushPhoneMapping : IEntityTypeConfiguration<PushPhone>
{
    public void Configure(EntityTypeBuilder<PushPhone> builder)
    {
        builder.Property(phone => phone.System).HasConversion<string>();
        builder.HasIndex(phone => phone.AddressIndex).IsUnique();
        builder.HasIndex(phone => phone.AccountId);
    }
}

internal sealed class LockScreenMapping : IEntityTypeConfiguration<LockScreen>
{
    public void Configure(EntityTypeBuilder<LockScreen> builder)
    {
        builder.Property(screen => screen.System).HasConversion<string>();
        builder.Property(screen => screen.Step).HasConversion<string>();
        builder.HasIndex(screen => new { screen.RideId, screen.AccountId }).IsUnique();
        builder.HasIndex(screen => screen.ChangedAt).HasFilter("is_waiting");
    }
}

internal sealed class NewsMapping : IEntityTypeConfiguration<News>
{
    public void Configure(EntityTypeBuilder<News> builder)
    {
        builder.Property(news => news.Group).HasConversion<string>();
        builder.Property(news => news.Texts).HasJson();
        builder.HasIndex(news => news.Until);
    }
}

internal sealed class SeenNewsMapping : IEntityTypeConfiguration<SeenNews>
{
    public void Configure(EntityTypeBuilder<SeenNews> builder)
    {
        builder.HasOne<News>().WithMany().HasForeignKey(seen => seen.NewsId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(seen => new { seen.AccountId, seen.NewsId }).IsUnique();
    }
}
