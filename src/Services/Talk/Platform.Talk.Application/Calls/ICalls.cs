using Platform.Talk.Domain.Calls;
using Platform.Talk.Domain.Chats;

namespace Platform.Talk.Application.Calls;

public interface ICallStore
{
    Task<Call?> FindAsync(CallId id, CancellationToken cancellationToken);

    Task<Call?> FindOpenAsync(Guid accountId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Call>> ListOpenAsync(CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<int, Call>> ListAsync(ChatId chatId, IReadOnlyCollection<int> numbers, CancellationToken cancellationToken);

    void Add(Call call);
}

public sealed record CallPass(string Company, string Room, string Secret, DateTimeOffset Until);

public interface ICallCompany
{
    bool IsReady { get; }

    Task<CallPass> LetInAsync(Guid callId, Guid accountId, CancellationToken cancellationToken);

    Task CloseAsync(Guid callId, CancellationToken cancellationToken);
}
