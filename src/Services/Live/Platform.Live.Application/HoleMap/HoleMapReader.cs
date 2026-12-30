using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Live.Application.Conditions;
using Platform.Live.Application.Dangers;
using Platform.Live.Application.DangerTypes;
using Platform.Live.Application.Roads;
using Platform.Live.Domain.Dangers;

namespace Platform.Live.Application.HoleMap;

public sealed record HoleMapOptions(TimeSpan RefreshAfter);

public sealed class HoleMapBuilder(
    IDangerStore dangers,
    IRoadStore roads,
    ILandmarkStore landmarks,
    DangerTypeReader types,
    IConditionStore conditions,
    DangerRules rules,
    ISettings settings,
    TimeProvider clock)
{
    public async Task<HoleMapCopy> BuildAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var all = await types.ListAsync(cancellationToken);
        var known = all.ToDictionary(type => type.Definition.Key, type => type.State);
        var seriousDepth = (await settings.ReadAsync(cancellationToken)).WholeNumber(LiveSettings.SeriousDepthCm);
        var active = await dangers.ListActiveAsync(now, cancellationToken);
        Danger[] warning =
            [.. active.Where(danger => known.TryGetValue(danger.Type, out var type) && danger.Warns(type, seriousDepth, now))];
        var covered = new CoveredHoles(
            all.ToDictionary(type => type.Definition.Key, type => type.Definition),
            rules.Limits.CoveredWithinMetres).Find(warning);
        return new HoleMapCopy(
            rules.Limits,
            warning.Select(danger => DangerForPhone.From(
                danger,
                covered.TryGetValue(danger.Id, out var stronger) && known[stronger].On ? stronger : danger.Type)),
            await roads.ListAsync(cancellationToken),
            await landmarks.ListAsync(cancellationToken),
            [.. all.Select(DangerTypeView.From)],
            [
                .. (await conditions.ReadAsync(cancellationToken)).Values
                    .Where(condition => condition.IsOn(now))
                    .OrderBy(condition => condition.Key, StringComparer.Ordinal)
                    .Select(condition => new ConditionForPhone(condition.Key, condition.EndsAt!.Value)),
            ]);
    }
}

public sealed class HoleMapReader(IServiceScopeFactory scopes, HoleMapOptions options, TimeProvider clock) : IDisposable
{
    private readonly SemaphoreSlim _building = new(1, 1);
    private volatile Built? _latest;

    public async Task<HoleMapCopy> ReadAsync(CancellationToken cancellationToken)
    {
        var asked = clock.GetTimestamp();

        if (_latest is { } latest && clock.GetElapsedTime(latest.StartedAt) < options.RefreshAfter)
        {
            return latest.Copy;
        }

        await _building.WaitAsync(cancellationToken);

        try
        {
            if (_latest is { } meanwhile && meanwhile.StartedAt >= asked)
            {
                return meanwhile.Copy;
            }

            var startedAt = clock.GetTimestamp();
            await using var scope = scopes.CreateAsyncScope();
            var copy = await scope.ServiceProvider.GetRequiredService<HoleMapBuilder>().BuildAsync(cancellationToken);
            _latest = new Built(copy, startedAt);
            return copy;
        }
        finally
        {
            _building.Release();
        }
    }

    public void Dispose() => _building.Dispose();

    private sealed record Built(HoleMapCopy Copy, long StartedAt);
}
