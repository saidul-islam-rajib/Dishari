using Platform.Domain;
using Platform.Evidence.Application.Misuse;
using Platform.Evidence.Domain.Misuse;
using Platform.Evidence.Domain.Senders;

namespace Platform.Evidence.Application.Senders;

public interface ISenderStore
{
    Task<Sender?> FindAsync(Guid accountId, CancellationToken cancellationToken);

    Task<bool> TrustsAnyAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken);

    Task<Sender> OpenAsync(Guid accountId, CancellationToken cancellationToken);

    Task ChangeAsync(Guid accountId, Action<Sender> change, CancellationToken cancellationToken);
}

public sealed class SenderCheck(ISenderStore senders, IMisuseStore steps, TimeProvider clock)
{
    public async Task<Result<Unit>> CheckAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var standing = await ReadStandingAsync(accountId, cancellationToken);
        var allowed = standing.CheckUploads();
        return allowed.Succeeded
            ? (await senders.FindAsync(accountId, cancellationToken) ?? new Sender(accountId)).Check(clock.GetUtcNow())
            : allowed;
    }

    public async Task<Standing> ReadStandingAsync(Guid accountId, CancellationToken cancellationToken) =>
        new(await steps.ListAsync(accountId, cancellationToken), clock.GetUtcNow());
}
