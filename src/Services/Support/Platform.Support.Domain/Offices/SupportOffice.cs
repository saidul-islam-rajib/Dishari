using Platform.Domain;

namespace Platform.Support.Domain.Offices;

public readonly record struct SupportOfficeId(Guid Value) : IEntityId<SupportOfficeId>
{
    public static SupportOfficeId From(Guid value) => new(value);
}

public sealed record OfficeHours(DayOfWeek Day, TimeOnly From, TimeOnly To);

public sealed record OfficeDetails
{
    public required string Name { get; init; }

    public required string Address { get; init; }

    public IReadOnlyList<OfficeHours> Hours { get; init; } = [];

    public IReadOnlyList<DateOnly> ClosedOn { get; init; } = [];

    public int VisitsAtOnce { get; init; }
}

public sealed class SupportOffice : AggregateRoot<SupportOfficeId>
{
    public SupportOffice(SupportOfficeId id, OfficeDetails details)
        : base(id) => Take(details);

    private SupportOffice()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public string Address { get; private set; } = string.Empty;

    public IReadOnlyList<OfficeHours> Hours { get; private set; } = [];

    public IReadOnlyList<DateOnly> ClosedOn { get; private set; } = [];

    public int VisitsAtOnce { get; private set; }

    public int Version { get; private set; } = 1;

    public void Change(OfficeDetails details)
    {
        Take(details);
        Version++;
    }

    public IEnumerable<DateTime> ListTimes(DateOnly day, TimeSpan length) =>
        ClosedOn.Contains(day)
            ? []
            : Hours
                .Where(hours => hours.Day == day.DayOfWeek)
                .SelectMany(hours => ListTimes(day, hours, length))
                .Distinct()
                .Order();

    private static IEnumerable<DateTime> ListTimes(DateOnly day, OfficeHours hours, TimeSpan length)
    {
        var closes = day.ToDateTime(hours.To);

        for (var at = day.ToDateTime(hours.From); at + length <= closes; at += length)
        {
            yield return at;
        }
    }

    private void Take(OfficeDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);
        Name = details.Name;
        Address = details.Address;
        Hours = [.. details.Hours.OrderBy(hours => hours.Day).ThenBy(hours => hours.From)];
        ClosedOn = [.. details.ClosedOn.Distinct().Order()];
        VisitsAtOnce = details.VisitsAtOnce;
    }
}
