using Platform.Application;
using Platform.Live.Application.DangerTypes;
using Platform.Live.Domain.Dangers;
using Platform.Live.Domain.DangerTypes;

namespace Platform.Live.Application.Dangers;

public sealed record DangerView(
    Guid Id,
    DangerDetails Details,
    DangerLevel Level,
    bool Warns,
    DangerState State,
    DangerConfirmation Confirmation,
    DateTimeOffset ConfirmedAt,
    DateTimeOffset? EndsAt,
    bool Ended,
    Guid? MergedInto,
    DateTimeOffset AddedAt,
    Guid AddedBy,
    DateTimeOffset ChangedAt,
    int Version);

public sealed class DangerViewer(IReadOnlyDictionary<string, DangerType> types, int seriousDepthCm, DateTimeOffset now)
{
    public DangerView Show(Danger danger)
    {
        ArgumentNullException.ThrowIfNull(danger);
        return new DangerView(
            danger.Id.Value,
            danger.Facts.Details,
            danger.Facts.Details.LevelFor(seriousDepthCm),
            types.TryGetValue(danger.Type, out var type) && danger.Warns(type, seriousDepthCm, now),
            danger.State,
            danger.Facts.Confirmation,
            danger.Facts.ConfirmedAt,
            danger.Facts.EndsAt,
            danger.HasEnded(now),
            danger.Facts.MergedInto,
            danger.AddedAt,
            danger.AddedBy,
            danger.ChangedAt,
            danger.Version);
    }
}

public sealed class DangerViewers(DangerTypeReader types, ISettings settings, TimeProvider clock)
{
    public async Task<DangerViewer> CreateAsync(CancellationToken cancellationToken)
    {
        var known = await types.ListAsync(cancellationToken);
        var values = await settings.ReadAsync(cancellationToken);
        return new DangerViewer(
            known.ToDictionary(type => type.Definition.Key, type => type.State),
            values.WholeNumber(LiveSettings.SeriousDepthCm),
            clock.GetUtcNow());
    }
}
