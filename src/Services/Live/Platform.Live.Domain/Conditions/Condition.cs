using Platform.Dangers;
using Platform.Domain;

namespace Platform.Live.Domain.Conditions;

public readonly record struct ConditionId(Guid Value) : IEntityId<ConditionId>
{
    public static ConditionId From(Guid value) => new(value);
}

public static class ConditionErrorCodes
{
    public const string Unknown = "conditions.unknown";
    public const string WrongTime = "conditions.wrong_time";
    public const string AlreadyOff = "conditions.already_off";
}

public sealed record ConditionText(string Name);

public sealed record ConditionDefinition
{
    public required string Key { get; init; }

    public required TimeLimits Minutes { get; init; }

    public required IReadOnlyDictionary<string, ConditionText> Texts { get; init; }

    public bool IsComplete => !string.IsNullOrWhiteSpace(Key)
        && Minutes.AreComplete
        && Texts.Count > 0
        && Texts.Values.All(text => !string.IsNullOrWhiteSpace(text.Name));
}

public sealed class Condition : AggregateRoot<ConditionId>
{
    private Condition(ConditionId id, string key)
        : base(id) => Key = key;

    private Condition()
    {
    }

    public string Key { get; private set; } = string.Empty;

    public DateTimeOffset? EndsAt { get; private set; }

    public int Version { get; private set; }

    public static Condition Create(ConditionId id, ConditionDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return new Condition(id, definition.Key);
    }

    public bool IsOn(DateTimeOffset now) => EndsAt > now;

    public Result<Unit> SwitchOn(ConditionDefinition definition, int? minutes, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var length = minutes ?? definition.Minutes.Default;

        if (!definition.Minutes.Allow(length))
        {
            return new Error(
                ConditionErrorCodes.WrongTime,
                ErrorKind.Invalid,
                "minutes",
                new Dictionary<string, object>
                {
                    ["minimum"] = definition.Minutes.Minimum,
                    ["maximum"] = definition.Minutes.Maximum,
                });
        }

        EndsAt = now.AddMinutes(length);
        Version++;
        return Unit.Value;
    }

    public Result<Unit> SwitchOff(DateTimeOffset now)
    {
        if (!IsOn(now))
        {
            return new Error(ConditionErrorCodes.AlreadyOff, ErrorKind.Conflict);
        }

        EndsAt = null;
        Version++;
        return Unit.Value;
    }
}
