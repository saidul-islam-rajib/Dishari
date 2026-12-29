using Platform.Domain;
using Platform.Live.Domain.Dangers;

namespace Platform.Live.Application.Dangers;

public sealed record DoubtCount(int Riders, DateTimeOffset Since);

public interface IDoubtStore
{
    Task<DangerDoubt> OpenAsync(DangerId dangerId, Guid doubtId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Danger>> ListDoubtedAsync(DateTimeOffset now, int size, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, DoubtCount>> CountAsync(
        IReadOnlyCollection<DangerId> dangers, CancellationToken cancellationToken);
}

public sealed class DangerDoubts(IDangerStore dangers, IDoubtStore doubts)
{
    public async Task<Result<Unit>> KeepAsync(
        Guid holeId, Guid doubtId, DateTimeOffset warnedAt, CancellationToken cancellationToken)
    {
        var danger = await dangers.FindAsync(new DangerId(holeId), cancellationToken);

        while (danger is { State: DangerState.Merged, Facts.MergedInto: { } kept })
        {
            danger = await dangers.FindAsync(new DangerId(kept), cancellationToken);
        }

        if (danger is { State: DangerState.Active })
        {
            (await doubts.OpenAsync(danger.Id, doubtId, cancellationToken)).Learn(warnedAt);
        }

        return Unit.Value;
    }

    public async Task<IReadOnlyList<DangerView>> AddAsync(
        IReadOnlyList<DangerView> shown, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(shown);
        var counts = await doubts.CountAsync([.. shown.Select(danger => new DangerId(danger.Id))], cancellationToken);
        return [.. shown.Select(danger => counts.TryGetValue(danger.Id, out var count) ? Doubt(danger, count) : danger)];
    }

    private static DangerView Doubt(DangerView danger, DoubtCount count) => danger with
    {
        WrongWarnings = count.Riders,
        RecheckAt = danger.RecheckAt < count.Since ? danger.RecheckAt : count.Since,
    };
}
