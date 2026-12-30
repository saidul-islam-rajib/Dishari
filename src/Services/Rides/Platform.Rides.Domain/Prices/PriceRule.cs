using Platform.Dangers;
using Platform.Domain;
using Platform.Rides.Domain.Areas;
using Platform.Rides.Domain.Routes;

namespace Platform.Rides.Domain.Prices;

public readonly record struct PriceRuleId(Guid Value) : IEntityId<PriceRuleId>
{
    public static PriceRuleId From(Guid value) => new(value);
}

public sealed record BusyHours(OpeningHours Hours, int Percent);

public sealed record BusyNow(int Percent, BusyReason Reason, DateTimeOffset Until);

public sealed record KnownExtra(string Name, Place Place, long Paisa);

public sealed record PriceDetails
{
    public long StartPaisa { get; init; }

    public long KilometrePaisa { get; init; }

    public long MinutePaisa { get; init; }

    public long LeastPaisa { get; init; }

    public int QuickPercent { get; init; }

    public int SaverPercent { get; init; }

    public int SaverWaitMinutes { get; init; }

    public IReadOnlyList<BusyHours> BusyHours { get; init; } = [];

    public IReadOnlyList<KnownExtra> Extras { get; init; } = [];
}

public sealed record PriceMoment(DateTime Local, DateTimeOffset Now, int HighestBusyPercent, int ExtraReachMetres);

public sealed class PriceRule : AggregateRoot<PriceRuleId>
{
    public PriceRule(PriceRuleId id, RideAreaId areaId, string kind, PriceDetails details)
        : base(id) => (AreaId, Kind, Details) = (areaId, kind, details);

    private PriceRule()
    {
    }

    public RideAreaId AreaId { get; private set; }

    public string Kind { get; private set; } = string.Empty;

    public PriceDetails Details { get; private set; } = new();

    public BusyNow? Busy { get; private set; }

    public int Version { get; private set; } = 1;

    public void Change(PriceDetails details)
    {
        Details = details;
        Version++;
    }

    public void SetBusy(BusyNow? busy)
    {
        Busy = busy;
        Version++;
    }

    public bool Offers(PriceLevel level) => level switch
    {
        PriceLevel.Quick => Details.QuickPercent > 0,
        PriceLevel.Saver => Details.SaverPercent > 0,
        _ => true,
    };

    public Price Count(Route route, PriceLevel level, PriceMoment moment)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(moment);
        List<PricePart> parts =
        [
            new(PricePartKind.Start, Taka.Round(Details.StartPaisa)),
            new(PricePartKind.Distance, Taka.Round(Details.KilometrePaisa * route.Kilometres())),
            new(PricePartKind.Time, Taka.Round(Details.MinutePaisa * route.Minutes())),
        ];
        parts.Add(new(PricePartKind.Least, Math.Max(0, Taka.Round(Details.LeastPaisa) - parts.Sum(part => part.Paisa))));
        var normal = parts.Sum(part => part.Paisa);
        var (percent, reason) = FindBusy(moment);
        parts.Add(new(PricePartKind.Busy, ShareOf(normal, percent)));

        if (level == PriceLevel.Quick)
        {
            parts.Add(new(PricePartKind.Quick, ShareOf(normal, Details.QuickPercent)));
        }

        if (level == PriceLevel.Saver)
        {
            parts.Add(new(PricePartKind.Saver, -ShareOf(normal, Details.SaverPercent)));
        }

        parts.AddRange(Details.Extras
            .Where(extra => route.MetresFrom(extra.Place) <= moment.ExtraReachMetres)
            .Select(extra => new PricePart(PricePartKind.Extra, Taka.Round(extra.Paisa), extra.Name)));
        return new Price([.. parts.Where(part => part.Paisa != 0)], percent, percent > 0 ? reason : null);
    }

    private (int Percent, BusyReason Reason) FindBusy(PriceMoment moment)
    {
        var planned = Details.BusyHours.Where(busy => busy.Hours.Holds(moment.Local))
            .Select(busy => busy.Percent).DefaultIfEmpty().Max();
        var (percent, reason) = Busy is { } now && now.Until > moment.Now && now.Percent >= planned
            ? (now.Percent, now.Reason)
            : (planned, BusyReason.Hours);
        return (Math.Min(percent, moment.HighestBusyPercent), reason);
    }

    private static long ShareOf(long paisa, int percent) => Taka.Round(paisa * percent / Taka.WholePercent);
}
