using Platform.Domain;

namespace Platform.Talk.Domain.Chats;

public readonly record struct ChatMessageId(Guid Value) : IEntityId<ChatMessageId>
{
    public static ChatMessageId From(Guid value) => new(value);
}

public readonly record struct ChatSubjectId(Guid Value) : IEntityId<ChatSubjectId>
{
    public static ChatSubjectId From(Guid value) => new(value);
}

public readonly record struct ChatWishId(Guid Value) : IEntityId<ChatWishId>
{
    public static ChatWishId From(Guid value) => new(value);
}

public enum SubjectKind
{
    Ride,
}

public sealed class ChatSubject : Entity<ChatSubjectId>
{
    public ChatSubject(ChatSubjectId id, SubjectKind kind, Guid subjectId, ChatId chatId)
        : base(id) => (Kind, SubjectId, ChatId) = (kind, subjectId, chatId);

    private ChatSubject()
    {
    }

    public SubjectKind Kind { get; private set; }

    public Guid SubjectId { get; private set; }

    public ChatId ChatId { get; private set; }

    public DateTimeOffset? BeganAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public bool Begin(DateTimeOffset at)
    {
        if (at <= BeganAt)
        {
            return false;
        }

        BeganAt = at;
        return EndedAt is null || at > EndedAt;
    }

    public void End(DateTimeOffset at) => EndedAt = EndedAt > at ? EndedAt : at;

    public bool IsRunning() => BeganAt is { } began && (EndedAt is not { } ended || began > ended);
}

public sealed class ChatMessage : Entity<ChatMessageId>
{
    public ChatMessage(ChatMessageId id, ChatId chatId, int number, Guid? subjectId, Guid by, DateTimeOffset sentAt, DateTimeOffset receivedAt)
        : base(id) => (ChatId, Number, SubjectId, By, SentAt, ReceivedAt) = (chatId, number, subjectId, by, sentAt, receivedAt);

    private ChatMessage()
    {
    }

    public ChatId ChatId { get; private set; }

    public int Number { get; private set; }

    public Guid? SubjectId { get; private set; }

    public Guid By { get; private set; }

    public byte[]? TextContent { get; private set; }

    public string? Quick { get; private set; }

    public bool IsCall { get; private set; }

    public DateTimeOffset SentAt { get; private set; }

    public DateTimeOffset ReceivedAt { get; private set; }

    public ChatMessage MarkCall()
    {
        IsCall = true;
        return this;
    }

    public ChatMessage Write(byte[]? textContent, string? quick)
    {
        (TextContent, Quick) = (textContent, quick);
        return this;
    }
}

public sealed class ChatWish : AggregateRoot<ChatWishId>
{
    public ChatWish(ChatWishId accountId)
        : base(accountId)
    {
    }

    private ChatWish()
    {
    }

    public bool StopsAll { get; private set; }

    public void Choose(bool stopsAll) => StopsAll = stopsAll;
}
