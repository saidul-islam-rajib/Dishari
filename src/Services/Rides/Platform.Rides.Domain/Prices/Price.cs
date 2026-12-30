namespace Platform.Rides.Domain.Prices;

public enum PriceLevel
{
    Normal,
    Quick,
    Saver,
}

public enum PricePartKind
{
    Start,
    Distance,
    Time,
    Least,
    Busy,
    Quick,
    Saver,
    Extra,
    Fixed,
}

public enum BusyReason
{
    Hours,
    Rain,
    Traffic,
    Event,
}

public sealed record PricePart(PricePartKind Kind, long Paisa, string? Name = null);

public sealed record Price(IReadOnlyList<PricePart> Parts, int BusyPercent = 0, BusyReason? BusyReason = null)
{
    public long Total() => Parts.Sum(part => part.Paisa);

    public long Fee(int percent) =>
        Taka.Round(Parts.Where(part => part.Kind != PricePartKind.Extra).Sum(part => part.Paisa) * percent / Taka.WholePercent);
}

internal static class Taka
{
    public const decimal WholePercent = 100;
    private const int Paisa = 100;

    public static long Round(decimal paisa) => (long)Math.Round(paisa / Paisa, MidpointRounding.AwayFromZero) * Paisa;
}
