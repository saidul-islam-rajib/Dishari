using Platform.Domain;
using Platform.Evidence.Domain.Senders;

namespace Platform.Evidence.Application.Senders;

public interface ISenderStore
{
    Task<Sender?> FindAsync(Guid accountId, CancellationToken cancellationToken);

    Task<bool> TrustsAnyAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken);

    Task<Sender> OpenAsync(Guid accountId, CancellationToken cancellationToken);

    Task ChangeAsync(Guid accountId, Action<Sender> change, CancellationToken cancellationToken);
}

public sealed class SenderCheck(ISenderStore senders, TimeProvider clock)
{
    public async Task<Result<Unit>> CheckAsync(Guid accountId, CancellationToken cancellationToken) =>
        (await senders.FindAsync(accountId, cancellationToken) ?? new Sender(accountId)).Check(clock.GetUtcNow());
}
