using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Live.Application.Access;
using Platform.Live.Domain;
using Platform.Live.Domain.DangerTypes;

namespace Platform.Live.Application.DangerTypes;

public sealed record DangerTypeView(
    string Key,
    bool On,
    bool CanBeMuted,
    bool Placed,
    bool Sized,
    IReadOnlyDictionary<string, DangerText> Texts)
{
    public static DangerTypeView From(KnownDangerType type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var definition = type.Definition;
        return new DangerTypeView(
            definition.Key, type.State.On, definition.CanBeMuted, definition.Placed, definition.Sized, definition.Texts);
    }
}

public sealed record ReadDangerTypes : IQuery<IReadOnlyList<DangerTypeView>>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class ReadDangerTypesHandler(DangerTypeReader types)
    : IRequestHandler<ReadDangerTypes, IReadOnlyList<DangerTypeView>>
{
    public async Task<Result<IReadOnlyList<DangerTypeView>>> HandleAsync(
        ReadDangerTypes request,
        CancellationToken cancellationToken) =>
        Result.Success<IReadOnlyList<DangerTypeView>>(
            [.. (await types.ListAsync(cancellationToken)).Select(DangerTypeView.From)]);
}

public sealed record DangerTypeForTeam(
    DangerTypeView Type,
    bool ClosedByVisit,
    int? EndsAfterMinutes,
    TimeLimits? EndsAfterLimits,
    int? RecheckAfterHours,
    TimeLimits? RecheckAfterLimits,
    int Version)
{
    public static DangerTypeForTeam From(KnownDangerType type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return new DangerTypeForTeam(
            DangerTypeView.From(type),
            type.Definition.ClosedByVisit,
            type.State.EndsAfterMinutes,
            type.Definition.EndsAfterMinutes,
            type.State.RecheckAfterHours,
            type.Definition.RecheckAfterHours,
            type.State.Version);
    }
}

public sealed record ListDangerTypes : IQuery<IReadOnlyList<DangerTypeForTeam>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewDangers);
}

public sealed class ListDangerTypesHandler(DangerTypeReader types)
    : IRequestHandler<ListDangerTypes, IReadOnlyList<DangerTypeForTeam>>
{
    public async Task<Result<IReadOnlyList<DangerTypeForTeam>>> HandleAsync(
        ListDangerTypes request,
        CancellationToken cancellationToken) =>
        Result.Success<IReadOnlyList<DangerTypeForTeam>>(
            [.. (await types.ListAsync(cancellationToken)).Select(DangerTypeForTeam.From)]);
}
