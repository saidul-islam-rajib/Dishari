using Platform.Talk.Domain.Chats;

namespace Platform.Talk.Application.Chats;

public interface IChatStore
{
    Task LockAsync(Guid id, CancellationToken cancellationToken);

    Task<Chat?> FindAsync(ChatId id, CancellationToken cancellationToken);

    Task<Chat?> FindPairAsync(Guid customerId, Guid riderId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Chat>> ListAsync(Guid accountId, DateTimeOffset? before, int most, CancellationToken cancellationToken);

    Task<ChatSubject?> FindSubjectAsync(ChatId chatId, Guid subjectId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ChatId>> ListOfSubjectAsync(Guid subjectId, CancellationToken cancellationToken);

    Task<ChatMessage?> FindMessageAsync(ChatMessageId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<ChatMessage>> ListMessagesAsync(ChatId chatId, int before, int most, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<ChatId, ChatMessage>> ListLastAsync(IReadOnlyCollection<ChatId> chats, CancellationToken cancellationToken);

    Task<int> CountAsync(Guid accountId, DateTimeOffset since, CancellationToken cancellationToken);

    Task<ChatWish?> FindWishAsync(Guid accountId, CancellationToken cancellationToken);

    Task ForgetAccountAsync(Guid accountId, DateTimeOffset now, CancellationToken cancellationToken);

    void Add(Chat chat);

    void Add(ChatSubject subject);

    void Add(ChatMessage message);

    void Add(ChatWish wish);
}
