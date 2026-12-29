using Platform.Application;
using Platform.Dangers;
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
    bool Filled,
    DateTimeOffset? RecheckAt,
    Guid? MergedInto,
    DateTimeOffset AddedAt,
    Guid? AddedBy,
    DateTimeOffset ChangedAt,
    int Version)
{
    public int WrongWarnings { get; init; }
}

public sealed class DangerViewer(
    IReadOnlyDictionary<string, DangerType> types,
    int seriousDepthCm,
    int fillingRecheckHours,
    DateTimeOffset now)
{
    public bool Warns(Danger danger)
    {
        ArgumentNullException.ThrowIfNull(danger);
        return types.TryGetValue(danger.Type, out var type) && danger.Warns(type, seriousDepthCm, now);
    }

    public DangerView Show(Danger danger)
    {
        ArgumentNullException.ThrowIfNull(danger);
        var type = types.GetValueOrDefault(danger.Type);
        return new DangerView(
            danger.Id.Value,
            danger.Facts.Details,
            danger.Facts.Details.LevelFor(seriousDepthCm),
            Warns(danger),
            danger.State,
            danger.Facts.Confirmation,
            danger.ConfirmedAt,
            danger.EndsAt,
            danger.HasEnded(now),
            danger.Filled,
            type is null || danger.HasEnded(now) ? null : danger.RecheckAt(type, fillingRecheckHours),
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
            values.WholeNumber(LiveSettings.FillingRecheckHours),
            clock.GetUtcNow());
    }
}
