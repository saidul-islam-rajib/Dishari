using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Reviews;

public interface IHoleProofStore
{
    Task<IReadOnlyList<Upload>> ListFilesAsync(Guid holeId, CancellationToken cancellationToken);

    Task<bool> LearnAsync(Guid holeId, int version, CancellationToken cancellationToken);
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

    public async Task FollowAsync(Guid holeId, int version, bool active, Guid? mergedInto, CancellationToken cancellationToken)
    {
        if (await store.LearnAsync(holeId, version, cancellationToken))
        {
            await PointAsync(holeId, active ? holeId : mergedInto, cancellationToken);
        }
    }
}
