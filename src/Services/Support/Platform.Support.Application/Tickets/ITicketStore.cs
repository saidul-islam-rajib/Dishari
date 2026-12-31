using Platform.Support.Domain.Tickets;

namespace Platform.Support.Application.Tickets;

public interface ITicketStore
{
    Task<SupportTicket?> FindAsync(SupportTicketId id, CancellationToken cancellationToken);

    Task LockAsync(Guid id, CancellationToken cancellationToken);

    Task<long> NextNumberAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<SupportTicket>> ListOwnAsync(Guid accountId, int most, CancellationToken cancellationToken);

    Task<IReadOnlyList<SupportTicket>> ListAsync(int mostClosed, CancellationToken cancellationToken);

    Task<int> CountAsync(Guid accountId, DateTimeOffset since, CancellationToken cancellationToken);

    Task<bool> HasAboutTripAsync(Guid accountId, Guid tripId, CancellationToken cancellationToken);

    Task<int> CountMessagesAsync(Guid accountId, DateTimeOffset since, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, int>> CountOpenAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<SupportTicketId>> ListWithoutPersonAsync(
        IReadOnlyList<Guid> members, CancellationToken cancellationToken);

    Task<IReadOnlyList<SupportTicketId>> ListLateAsync(DateTimeOffset now, CancellationToken cancellationToken);

    Task<TicketMessage?> FindMessageAsync(TicketMessageId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<TicketMessage>> ListMessagesAsync(SupportTicketId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<TicketMessage>> ListMessagesAsync(
        IReadOnlyList<SupportTicketId> ids, CancellationToken cancellationToken);

    Task<IReadOnlyList<TicketStep>> ListStepsAsync(SupportTicketId id, CancellationToken cancellationToken);

    Task<SupportMember?> FindMemberAsync(SupportMemberId id, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, string>> ReadNamesAsync(CancellationToken cancellationToken);

    Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken);

    void Add(SupportTicket ticket);

    void Add(TicketMessage message);

    void Add(TicketStep step);

    void Add(SupportMember member);
}
