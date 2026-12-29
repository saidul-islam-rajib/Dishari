using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Live.Application.Access;
using Platform.Live.Domain;
using Platform.Live.Domain.Conditions;

namespace Platform.Live.Application.Conditions;

public interface IConditionCatalog
{
    IReadOnlyList<ConditionDefinition> All { get; }
}

public interface IConditionStore
{
    Task<IReadOnlyDictionary<string, Condition>> ReadAsync(CancellationToken cancellationToken);

    Task<Condition?> FindAsync(string key, CancellationToken cancellationToken);

    void Add(Condition condition);
}

public sealed record ConditionView(
    string Key,
    bool On,
    DateTimeOffset? EndsAt,
    TimeLimits Minutes,
    IReadOnlyDictionary<string, ConditionText> Texts,
    int Version)
{
    public static ConditionView From(ConditionDefinition definition, Condition? condition, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var isOn = condition?.IsOn(now) == true;
        return new ConditionView(
            definition.Key,
            isOn,
            isOn ? condition!.EndsAt : null,
            definition.Minutes,
            definition.Texts,
            condition?.Version ?? 0);
    }
}

public sealed record ListConditions : IQuery<IReadOnlyList<ConditionView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewDangers);
}

public sealed class ListConditionsHandler(IConditionCatalog catalog, IConditionStore store, TimeProvider clock)
    : IRequestHandler<ListConditions, IReadOnlyList<ConditionView>>
{
    public async Task<Result<IReadOnlyList<ConditionView>>> HandleAsync(
        ListConditions request,
        CancellationToken cancellationToken)
    {
        var known = await store.ReadAsync(cancellationToken);
        var now = clock.GetUtcNow();
        return Result.Success<IReadOnlyList<ConditionView>>(
            [.. catalog.All.Select(definition => ConditionView.From(definition, known.GetValueOrDefault(definition.Key), now))]);
    }
}

public sealed record SwitchCondition(string? Key, bool On, int? Minutes, int Version, string? Reason)
    : ICommand<ConditionView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeConditions);

    public AuditSubject Audit => new(On ? "conditions.on" : "conditions.off", Key ?? string.Empty, Reason);
}

public sealed class SwitchConditionHandler(
    IConditionCatalog catalog,
    IConditionStore store,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<SwitchCondition, ConditionView>
{
    public async Task<Result<ConditionView>> HandleAsync(SwitchCondition request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (catalog.All.SingleOrDefault(definition => definition.Key == request.Key) is not { } definition)
        {
            return new Error(ConditionErrorCodes.Unknown, ErrorKind.NotFound, "key");
        }

        var known = await store.FindAsync(definition.Key, cancellationToken);

        if ((known?.Version ?? 0) != request.Version)
        {
            return new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict);
        }

        var condition = known ?? Condition.Create(new ConditionId(identifiers.Next()), definition);
        var now = clock.GetUtcNow();
        var switched = request.On ? condition.SwitchOn(definition, request.Minutes, now) : condition.SwitchOff(now);

        if (!switched.Succeeded)
        {
            return Result.Failure<ConditionView>(switched.Errors);
        }

        if (known is null)
        {
            store.Add(condition);
        }

        return ConditionView.From(definition, condition, now);
    }
}
