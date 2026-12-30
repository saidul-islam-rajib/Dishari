using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Persistence;
using Platform.Talk.Application.Chats;
using Platform.Talk.Application.Notices;
using Platform.Talk.Domain.Chats;
using Platform.Talk.Domain.Notices;
using Platform.Talk.Infrastructure.Persistence;

namespace Platform.Talk.Infrastructure.Chats;

public sealed class ChatStore(TalkContext context) : IChatStore, IRidePeople
{
    public Task<Guid?> FindCustomerAsync(Guid rideId, Guid riderId, CancellationToken cancellationToken) =>
        context.Chats.Where(chat => chat.RiderId == riderId && chat.ActiveSubjectId == rideId)
            .Select(chat => (Guid?)chat.CustomerId)
            .FirstOrDefaultAsync(cancellationToken);

    public Task LockAsync(Guid id, CancellationToken cancellationToken) => context.LockAsync(id, cancellationToken);

    public async Task<Chat?> FindAsync(ChatId id, CancellationToken cancellationToken)
    {
        var chat = await context.Chats.FindAsync([id], cancellationToken);

        if (chat is not null && context.Entry(chat).State == EntityState.Unchanged)
        {
            await context.Entry(chat).ReloadAsync(cancellationToken);
        }

        return chat;
    }

    public Task<Chat?> FindPairAsync(Guid customerId, Guid riderId, CancellationToken cancellationToken) =>
        context.Chats.SingleOrDefaultAsync(chat => chat.CustomerId == customerId && chat.RiderId == riderId, cancellationToken);

    public async Task<IReadOnlyList<Chat>> ListAsync(Guid accountId, DateTimeOffset? before, int most, CancellationToken cancellationToken) =>
        await context.Chats.AsNoTracking()
            .Where(chat => (chat.CustomerId == accountId || chat.RiderId == accountId) && (before == null || chat.LastAt < before))
            .OrderByDescending(chat => chat.LastAt)
            .Take(most)
            .ToListAsync(cancellationToken);

    public Task<ChatSubject?> FindSubjectAsync(ChatId chatId, Guid subjectId, CancellationToken cancellationToken) =>
        context.ChatSubjects.SingleOrDefaultAsync(subject => subject.ChatId == chatId && subject.SubjectId == subjectId, cancellationToken);

    public async Task<IReadOnlyList<ChatId>> ListOfSubjectAsync(Guid subjectId, CancellationToken cancellationToken) =>
        await context.ChatSubjects.Where(subject => subject.SubjectId == subjectId)
            .OrderBy(subject => subject.BeganAt)
            .Select(subject => subject.ChatId)
            .ToListAsync(cancellationToken);

    public Task<ChatMessage?> FindMessageAsync(ChatMessageId id, CancellationToken cancellationToken) =>
        context.ChatMessages.SingleOrDefaultAsync(message => message.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ChatMessage>> ListMessagesAsync(ChatId chatId, int before, int most, CancellationToken cancellationToken) =>
        await context.ChatMessages.AsNoTracking()
            .Where(message => message.ChatId == chatId && message.Number < before)
            .OrderByDescending(message => message.Number)
            .Take(most)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<ChatId, ChatMessage>> ListLastAsync(IReadOnlyCollection<ChatId> chats, CancellationToken cancellationToken) =>
        await context.ChatMessages.AsNoTracking()
            .Where(message => chats.Contains(message.ChatId)
                && context.Chats.Any(chat => chat.Id == message.ChatId && chat.LastNumber == message.Number))
            .ToDictionaryAsync(message => message.ChatId, cancellationToken);

    public Task<int> CountAsync(Guid accountId, DateTimeOffset since, CancellationToken cancellationToken) =>
        context.ChatMessages.CountAsync(message => message.By == accountId && message.ReceivedAt > since, cancellationToken);

    public Task<ChatWish?> FindWishAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var id = new ChatWishId(accountId);
        return context.ChatWishes.SingleOrDefaultAsync(wish => wish.Id == id, cancellationToken);
    }

    public async Task ForgetAccountAsync(Guid accountId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var wish = new ChatWishId(accountId);
        var notices = new NoticeWishId(accountId);
        await context.NoticeWishes.Where(known => known.Id == notices).ExecuteDeleteAsync(cancellationToken);
        await context.Notices.Where(notice => notice.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
        await context.PushPhones.Where(phone => phone.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
        await context.LockScreens.Where(screen => screen.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
        await context.SeenNews.Where(seen => seen.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
        await context.ChatWishes.Where(known => known.Id == wish).ExecuteDeleteAsync(cancellationToken);

        foreach (var chat in await context.Chats.Where(chat => chat.CustomerId == accountId || chat.RiderId == accountId).ToListAsync(cancellationToken))
        {
            chat.Leave(accountId, now);

            if (chat.IsEmpty())
            {
                context.Chats.Remove(chat);
            }
        }
    }

    public void Add(Chat chat) => context.Chats.Add(chat);

    public void Add(ChatSubject subject) => context.ChatSubjects.Add(subject);

    public void Add(ChatMessage message) => context.ChatMessages.Add(message);

    public void Add(ChatWish wish) => context.ChatWishes.Add(wish);
}

internal sealed class ChatMapping : IEntityTypeConfiguration<Chat>
{
    public void Configure(EntityTypeBuilder<Chat> builder)
    {
        builder.Property(chat => chat.Customer).HasJson();
        builder.Property(chat => chat.Rider).HasJson();
        builder.Property(chat => chat.Version).IsConcurrencyToken();
        builder.HasIndex(chat => new { chat.CustomerId, chat.RiderId }).IsUnique();
        builder.HasIndex(chat => new { chat.RiderId, chat.LastAt });
        builder.HasIndex(chat => new { chat.CustomerId, chat.LastAt });
    }
}

internal sealed class ChatSubjectMapping : IEntityTypeConfiguration<ChatSubject>
{
    public void Configure(EntityTypeBuilder<ChatSubject> builder)
    {
        builder.Property(subject => subject.Kind).HasConversion<string>();
        builder.HasOne<Chat>().WithMany().HasForeignKey(subject => subject.ChatId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(subject => new { subject.SubjectId, subject.ChatId }).IsUnique();
    }
}

internal sealed class ChatMessageMapping : IEntityTypeConfiguration<ChatMessage>
{
    public void Configure(EntityTypeBuilder<ChatMessage> builder)
    {
        builder.HasOne<Chat>().WithMany().HasForeignKey(message => message.ChatId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(message => new { message.ChatId, message.Number }).IsUnique();
        builder.HasIndex(message => new { message.By, message.ReceivedAt });
    }
}
