using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Reviews;

public interface IHoleProofStore
{
    Task<IReadOnlyList<Upload>> ListFilesAsync(Guid holeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Upload>> ListFilesOfAsync(Report report, CancellationToken cancellationToken);

    Task<bool> IsGoneAsync(Guid holeId, CancellationToken cancellationToken);

    Task<Guid?> FindHoleOfAsync(Upload file, CancellationToken cancellationToken);

    Task<bool> LearnAsync(Guid holeId, int version, bool active, CancellationToken cancellationToken);
}

public sealed class HoleProof(IHoleProofStore store, TimeProvider clock)
{
    public async Task PointAsync(Guid holeId, Guid? target, CancellationToken cancellationToken)
    {
        foreach (var file in await store.ListFilesAsync(holeId, cancellationToken))
        {
            if (target is { } hole)
            {
                file.Prove(hole);
            }
            else
            {
                file.LetGo(clock.GetUtcNow());
            }
        }
    }

    public async Task AddAsync(Report report, Guid holeId, CancellationToken cancellationToken)
    {
        foreach (var file in await store.ListFilesOfAsync(report, cancellationToken))
        {
            file.Prove(holeId);
        }
    }

    public async Task ProveAsync(Upload file, Guid holeId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);

        if (!await store.IsGoneAsync(holeId, cancellationToken))
        {
            file.Prove(holeId);
        }
    }

    public async Task ProtectAsync(Upload file, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);

        if (await store.FindHoleOfAsync(file, cancellationToken) is { } hole)
        {
            file.Prove(hole);
        }
    }

    public async Task FollowAsync(Guid holeId, int version, bool active, Guid? mergedInto, CancellationToken cancellationToken)
    {
        if (await store.LearnAsync(holeId, version, active, cancellationToken))
        {
            await PointAsync(holeId, active ? holeId : mergedInto, cancellationToken);
        }
    }
}
