using Microsoft.EntityFrameworkCore;
using Platform.Application;
using Platform.Talk.Domain.Chats;
using Platform.Talk.Infrastructure.Persistence;

namespace Platform.Talk.Infrastructure.OwnParts;

internal sealed class TalkParts(TalkContext context, IPersonalData personalData) : IOwnParts
{
    public IReadOnlyCollection<Type> Entities { get; } = [typeof(Chat), typeof(ChatMessage), typeof(ChatWish)];

    public async Task<IReadOnlyDictionary<string, object>> ReadAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var wish = new ChatWishId(accountId);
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
            ["stopsAllMessages"] = await context.ChatWishes.AnyAsync(known => known.Id == wish && known.StopsAll, cancellationToken),
        };
    }
}
