using Platform.Dangers;
using Platform.Domain;

namespace Platform.Live.Domain.DangerTypes;

public readonly record struct DangerTypeId(Guid Value) : IEntityId<DangerTypeId>
{
    public static DangerTypeId From(Guid value) => new(value);
}

public sealed record DangerTypeChoice(bool On, int? EndsAfterMinutes, int? RecheckAfterHours);

public sealed class DangerType : AggregateRoot<DangerTypeId>
{
    private DangerType(DangerTypeId id, DangerTypeDefinition definition)
        : base(id)
    {
        Key = definition.Key;
        On = true;
        EndsAfterMinutes = definition.EndsAfterMinutes?.Default;
        RecheckAfterHours = definition.RecheckAfterHours?.Default;
    }

    private DangerType()
    {
    }

    public string Key { get; private set; } = string.Empty;

    public bool On { get; private set; }

    public int? EndsAfterMinutes { get; private set; }

    public int? RecheckAfterHours { get; private set; }

    public int Version { get; private set; }

    public static DangerType Create(DangerTypeId id, DangerTypeDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return new DangerType(id, definition);
    }

    public DateTimeOffset? EndOf(DateTimeOffset start) =>
        EndsAfterMinutes is { } minutes ? start.AddMinutes(minutes) : null;

    public Result<Unit> Change(DangerTypeDefinition definition, DangerTypeChoice choice)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(choice);
        Error[] errors =
        [
            .. Check(definition.EndsAfterMinutes, choice.EndsAfterMinutes, "endsAfterMinutes"),
            .. Check(definition.RecheckAfterHours, choice.RecheckAfterHours, "recheckAfterHours"),
        ];

        if (errors.Length > 0)
        {
            return Result.Failure<Unit>(errors);
        }

        if (choice == new DangerTypeChoice(On, EndsAfterMinutes, RecheckAfterHours))
        {
            return new Error(DangerTypeErrorCodes.Unchanged, ErrorKind.Conflict);
        }

        On = choice.On;
        EndsAfterMinutes = choice.EndsAfterMinutes;
        RecheckAfterHours = choice.RecheckAfterHours;
        Version++;
        return Unit.Value;
    }

    private static IEnumerable<Error> Check(TimeLimits? limits, int? value, string field)
    {
        if (limits is null && value is not null)
        {
            yield return new Error(DangerTypeErrorCodes.NoTime, ErrorKind.Invalid, field);
        }
        else if (limits is not null && (value is null || !limits.Allow(value.Value)))
        {
            yield return new Error(
                DangerTypeErrorCodes.WrongTime,
                ErrorKind.Invalid,
                field,
                new Dictionary<string, object> { ["minimum"] = limits.Minimum, ["maximum"] = limits.Maximum });
        }
    }
}
