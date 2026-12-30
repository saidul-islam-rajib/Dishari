using Platform.Dangers;
using Platform.Domain;

namespace Platform.Rides.Domain.Prices;

public readonly record struct FixedPriceId(Guid Value) : IEntityId<FixedPriceId>
{
    public static FixedPriceId From(Guid value) => new(value);
}

public sealed record FixedPriceDetails(
    string Name, string Kind, IReadOnlyList<Place> Area, IReadOnlyList<Place> Special, long Paisa);

public sealed class FixedPrice : AggregateRoot<FixedPriceId>
{
    public FixedPrice(FixedPriceId id, FixedPriceDetails details)
        : base(id) => Take(details);

    private FixedPrice()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public string Kind { get; private set; } = string.Empty;

    public IReadOnlyList<Place> Area { get; private set; } = [];

    public IReadOnlyList<Place> Special { get; private set; } = [];

    public long Paisa { get; private set; }

    public int Version { get; private set; } = 1;

    public void Change(FixedPriceDetails details)
    {
        Take(details);
        Version++;
    }

    public bool Fits(string kind, Place from, Place to)
    {
        var (area, special) = (new Area(Area), new Area(Special));
        return kind == Kind && ((area.Holds(from) && special.Holds(to)) || (special.Holds(from) && area.Holds(to)));
    }

    public Price ToPrice() => new([new PricePart(PricePartKind.Fixed, Paisa, Name)]);

    private void Take(FixedPriceDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);
        (Name, Kind, Area, Special, Paisa) = details;
    }
}
