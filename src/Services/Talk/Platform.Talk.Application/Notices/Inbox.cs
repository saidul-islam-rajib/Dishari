using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Talk.Domain.Notices;

namespace Platform.Talk.Application.Notices;

public static class NewsKinds
{
    public static string Of(NoticeGroup group) => $"news.{group}";
}

public sealed record InboxItem(Guid Id, string Kind, NoticeGroup Group, Guid? SubjectId, string Title, string Text, DateTimeOffset At, bool IsNew);

public sealed record NoticeChoices(bool WantsOffers, bool WantsLockScreen, bool IsLockScreenOn);

public sealed record Inbox(IReadOnlyList<InboxItem> Items, bool HasOlder, IReadOnlyDictionary<NoticeGroup, int> New, NoticeChoices Choices);

public sealed class InboxReader(INoticeStore notices, INewsStore news, IMessageTexts texts, ISettings settings, TimeProvider clock)
{
    public async Task<NoticeChoices> ReadChoicesAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var wish = await notices.FindWishAsync(accountId, cancellationToken) ?? new NoticeWish(new NoticeWishId(accountId));
        return new NoticeChoices(
            wish.WantsOffers, wish.WantsLockScreen, (await settings.ReadAsync(cancellationToken)).Switch(TalkSettings.LockScreenIsOn));
    }

    public async Task<IReadOnlyList<(News News, bool IsNew)>> ListNewsAsync(
        Guid accountId, NoticeGroup? group, bool withOffers, CancellationToken cancellationToken)
    {
        var open = (await news.ListOpenAsync(group, clock.GetUtcNow(), cancellationToken))
            .Where(item => withOffers || item.Group != NoticeGroup.Offers).ToList();
        var seen = await news.ListSeenAsync(accountId, [.. open.Select(item => item.Id)], cancellationToken);
        return [.. open.Select(item => (item, !seen.Contains(item.Id)))];
    }

    public async Task<Inbox> ReadAsync(Guid accountId, NoticeGroup? group, DateTimeOffset? before, string language, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var until = before is { } time && time < now ? time : now.AddTicks(1);
        var most = (await settings.ReadAsync(cancellationToken)).WholeNumber(TalkSettings.PageSize);
        var choices = await ReadChoicesAsync(accountId, cancellationToken);
        var open = await ListNewsAsync(accountId, null, choices.WantsOffers, cancellationToken);
        var own = await notices.ListAsync(accountId, group, until, most + 1, cancellationToken);
        var items = own.Select(notice => new InboxItem(
                notice.Id.Value,
                notice.Kind,
                notice.Group,
                notice.SubjectId,
                texts.Write(language, NoticeKeys.TitleOf(notice.Kind)),
                texts.Write(language, NoticeKeys.TextOf(notice.Kind)),
                notice.DueAt,
                notice.ReadAt is null))
            .Concat(open.Where(item => item.News.At < until && (group is null || item.News.Group == group)).Select(item => Write(item.News, item.IsNew, language)))
            .OrderByDescending(item => item.At)
            .Take(most + 1)
            .ToList();
        var counts = new Dictionary<NoticeGroup, int>(await notices.CountUnreadAsync(accountId, now, cancellationToken));

        foreach (var (item, _) in open.Where(item => item.IsNew))
        {
            counts[item.Group] = counts.GetValueOrDefault(item.Group) + 1;
        }

        return new Inbox([.. items.Take(most)], items.Count > most, counts, choices);
    }

    private static InboxItem Write(News item, bool isNew, string language)
    {
        var (title, text) = item.In(language);
        return new InboxItem(item.Id.Value, NewsKinds.Of(item.Group), item.Group, null, title, text, item.At, isNew);
    }
}

public sealed record ReadInbox(NoticeGroup? Group, DateTimeOffset? Before, string? Language) : IQuery<Inbox>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadInboxHandler(InboxReader inbox, ICurrentUser user) : IRequestHandler<ReadInbox, Inbox>
{
    public async Task<Result<Inbox>> HandleAsync(ReadInbox request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await inbox.ReadAsync(
            user.AccountId!.Value, request.Group, request.Before?.ToUniversalTime(), request.Language ?? string.Empty, cancellationToken);
    }
}

public sealed record OpenNotices(IReadOnlyList<Guid>? Ids, NoticeGroup? Group) : ICommand<Unit>
{
    public const int MostIds = 200;

    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class OpenNoticesValidator : AbstractValidator<OpenNotices>
{
    public OpenNoticesValidator() =>
        RuleFor(request => request.Ids).Must(ids => ids is null || ids.Count <= OpenNotices.MostIds).WithErrorCode(RequestErrorCodes.TooLong);
}

public sealed class OpenNoticesHandler(
    INoticeStore notices, INewsStore news, InboxReader inbox, IIdentifierSource identifiers, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<OpenNotices, Unit>
{
    public async Task<Result<Unit>> HandleAsync(OpenNotices request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (account, now) = (user.AccountId!.Value, clock.GetUtcNow());
        await notices.LockAsync(account, cancellationToken);

        foreach (var notice in await notices.ListUnreadAsync(account, request.Group, request.Ids, now, cancellationToken))
        {
            notice.Read(now);
        }

        foreach (var (item, isNew) in await inbox.ListNewsAsync(account, request.Group, withOffers: true, cancellationToken))
        {
            if (isNew && request.Ids?.Contains(item.Id.Value) != false)
            {
                news.Add(new SeenNews(new SeenNewsId(identifiers.Next()), item.Id, account));
            }
        }

        return Unit.Value;
    }
}

public sealed record ChooseNotices(bool WantsOffers, bool WantsLockScreen) : ICommand<NoticeChoices>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ChooseNoticesHandler(INoticeStore notices, IPhoneBook phones, InboxReader inbox, ICurrentUser user)
    : IRequestHandler<ChooseNotices, NoticeChoices>
{
    public async Task<Result<NoticeChoices>> HandleAsync(ChooseNotices request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var account = user.AccountId!.Value;
        await notices.LockAsync(account, cancellationToken);
        var wish = await notices.FindWishAsync(account, cancellationToken);

        if (wish is null)
        {
            wish = new NoticeWish(new NoticeWishId(account));
            notices.Add(wish);
        }

        wish.Choose(request.WantsOffers, request.WantsLockScreen);

        if (!request.WantsLockScreen)
        {
            foreach (var screen in await phones.ListOwnScreensAsync(account, cancellationToken))
            {
                screen.Hide();
            }
        }

        return (await inbox.ReadChoicesAsync(account, cancellationToken)) with { WantsOffers = wish.WantsOffers, WantsLockScreen = wish.WantsLockScreen };
    }
}
