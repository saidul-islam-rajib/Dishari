using Microsoft.EntityFrameworkCore;
using Platform.Application;
using Platform.Talk.Domain.Calls;
using Platform.Talk.Domain.Chats;
using Platform.Talk.Domain.Notices;
using Platform.Talk.Infrastructure.Persistence;

namespace Platform.Talk.Infrastructure.OwnParts;

internal sealed class TalkParts(TalkContext context, IPersonalData personalData) : IOwnParts
{
    public IReadOnlyCollection<Type> Entities { get; } = [typeof(Chat), typeof(ChatMessage), typeof(ChatWish), typeof(Call), typeof(Notice), typeof(NoticeWish), typeof(PushPhone), typeof(LockScreen), typeof(SeenNews), typeof(News)];

    public async Task<IReadOnlyDictionary<string, object>> ReadAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var wish = new ChatWishId(accountId);
        var notices = new NoticeWishId(accountId);
        return new Dictionary<string, object>
        {
            ["chats"] = (await context.Chats.AsNoTracking()
                    .Where(chat => chat.CustomerId == accountId || chat.RiderId == accountId)
                    .OrderBy(chat => chat.OpenedAt)
                    .ToListAsync(cancellationToken))
                .Select(chat => new { chat.OpenedAt, chat.LastAt, IsCustomer = chat.CustomerId == accountId, chat.SideOf(accountId).StoppedAt }),
            ["chatMessages"] = (await context.ChatMessages.AsNoTracking()
                    .Where(message => message.By == accountId)
                    .OrderBy(message => message.ReceivedAt)
                    .ToListAsync(cancellationToken))
                .Select(message => new
                {
                    Text = message.TextContent is { } text ? personalData.Reveal(text) : null,
                    message.Quick,
                    message.SentAt,
                }),
            ["calls"] = (await context.Calls.AsNoTracking()
                    .Where(call => call.By == accountId || call.To == accountId)
                    .OrderBy(call => call.StartedAt)
                    .ToListAsync(cancellationToken))
                .Select(call => new { call.StartedAt, ByYou = call.By == accountId, State = call.State.ToString(), Seconds = call.Seconds() }),
            ["notices"] = await context.Notices.AsNoTracking()
                .Where(notice => notice.AccountId == accountId)
                .OrderBy(notice => notice.DueAt)
                .Select(notice => new { notice.Kind, notice.DueAt, notice.ReadAt })
                .ToListAsync(cancellationToken),
            ["noticeChoices"] = await context.NoticeWishes.Where(known => known.Id == notices)
                .Select(known => new { known.WantsOffers, known.WantsLockScreen })
                .ToListAsync(cancellationToken),
            ["phonesForNotices"] = await context.PushPhones.Where(phone => phone.AccountId == accountId)
                .Select(phone => new { phone.System, phone.Language, phone.SeenAt })
                .ToListAsync(cancellationToken),
            ["ridesOnLockScreen"] = await context.LockScreens.CountAsync(screen => screen.AccountId == accountId, cancellationToken),
            ["newsOpened"] = await context.SeenNews.CountAsync(seen => seen.AccountId == accountId, cancellationToken),
            ["newsWritten"] = await context.News.CountAsync(news => news.By == accountId, cancellationToken),
            ["stopsAllMessages"] = await context.ChatWishes.AnyAsync(known => known.Id == wish && known.StopsAll, cancellationToken),
        };
    }
}
