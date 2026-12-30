namespace Platform.Rides.Domain.Trips;

public sealed record CarriedPart(Guid Id, long Paisa);

public sealed record TripExtras(IReadOnlyList<CarriedPart> Fines, IReadOnlyList<CarriedPart> Credits)
{
    public static TripExtras None { get; } = new([], []);

    public bool IsEmpty() => Fines.Count + Credits.Count == 0;

    public long FinePaisa() => Fines.Sum(part => part.Paisa);

    public long CreditPaisa() => Credits.Sum(part => part.Paisa);

    public long ToPay(long price) => price + FinePaisa() - CreditPaisa();

    public TripExtras Fit(long price)
    {
        List<CarriedPart> fitting = [];

        foreach (var credit in Credits.Where(credit => fitting.Sum(part => part.Paisa) + credit.Paisa <= price))
        {
            fitting.Add(credit);
        }

        return this with { Credits = fitting };
    }
}
