using Platform.Domain;

namespace Platform.Support.Domain.Numbers;

public readonly record struct CheckedNumberId(Guid Value) : IEntityId<CheckedNumberId>
{
    public static CheckedNumberId From(Guid value) => new(value);
}

public static class NumberErrorCodes
{
    public const string Unknown = "emergency_numbers.unknown";
    public const string Known = "emergency_numbers.known";
}

public enum NumberKind
{
    Ambulance,
    Police,
    Fire,
    Hospital,
    RoadOffice,
    Other,
}

public sealed record OpenHours(TimeOnly From, TimeOnly To);

public sealed record NumberDetails
{
    public required NumberKind Kind { get; init; }

    public required string Office { get; init; }

    public required string Number { get; init; }

    public required string Source { get; init; }

    public OpenHours? Hours { get; init; }

    public int Place { get; init; }

    public IReadOnlyList<string> Roads { get; init; } = [];
}

public sealed class CheckedNumber : AggregateRoot<CheckedNumberId>
{
    public CheckedNumber(CheckedNumberId id, NumberDetails details)
        : base(id) => Take(details);

    private CheckedNumber()
    {
    }

    public NumberKind Kind { get; private set; }

    public string Office { get; private set; } = string.Empty;

    public string Number { get; private set; } = string.Empty;

    public string Source { get; private set; } = string.Empty;

    public OpenHours? Hours { get; private set; }

    public int Place { get; private set; }

    public IReadOnlyList<string> Roads { get; private set; } = [];

    public DateTimeOffset? CheckedAt { get; private set; }

    public Guid? CheckedBy { get; private set; }

    public int Version { get; private set; } = 1;

    public void Change(NumberDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);

        if ((Kind, Office, Number, Source, Hours) != (details.Kind, details.Office, details.Number, details.Source, details.Hours)
            || !Roads.SequenceEqual(details.Roads))
        {
            CheckedAt = null;
            CheckedBy = null;
        }

        Take(details);
        Version++;
    }

    public void Check(Guid by, DateTimeOffset now)
    {
        CheckedAt = now;
        CheckedBy = by;
        Version++;
    }

    public bool NeedsCheck(int days, DateTimeOffset now) => CheckedAt is not { } at || at.AddDays(days) <= now;

    private void Take(NumberDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);
        Kind = details.Kind;
        Office = details.Office;
        Number = details.Number;
        Source = details.Source;
        Hours = details.Hours;
        Place = details.Place;
        Roads = [.. details.Roads];
    }
}
