using Platform.Evidence.Domain.Misuse;

namespace Platform.Evidence.Application.Misuse;

public interface IMisuseStore
{
    Task WaitForTurnAsync(Guid accountId, CancellationToken cancellationToken);

    Task<MisuseStep?> FindAsync(StepId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<MisuseStep>> ListAsync(Guid accountId, CancellationToken cancellationToken);

    Task<IReadOnlyList<MisuseStep>> ListAskedAsync(CancellationToken cancellationToken);

    Task ForgetAsync(Guid accountId, CancellationToken cancellationToken);

    void Add(MisuseStep step);
}
