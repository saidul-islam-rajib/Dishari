using Platform.Domain;
using Platform.Payments.Domain.Book;

namespace Platform.Payments.Domain.Earnings;

public readonly record struct FinishedOrderId(Guid Value) : IEntityId<FinishedOrderId>
{
    public static FinishedOrderId From(Guid value) => new(value);
}

public enum OrderCheck
{
    None,
    Waiting,
    Cleared,
    Refused,
}

public sealed record Parts(long Price, long CompanyPart, long Fee, long Tip, long FineCredit)
{
    public long OfPayer => Price - CompanyPart - FineCredit + Tip;

    public long OfEarner => Price - Fee + Tip;

    public bool AreRight =>
        new[] { Price, CompanyPart, Fee, Tip, FineCredit }.All(part => part is >= 0 and <= Booking.Most)
        && CompanyPart + FineCredit <= Price
        && Fee <= Price;
}

public sealed class FinishedOrder : AggregateRoot<FinishedOrderId>
{
    public FinishedOrder(
        FinishedOrderId id,
        string kind,
        Guid orderId,
        Guid earnerId,
        Guid payerId,
        DateTimeOffset finishedAt,
        bool isCash,
        Parts parts,
        long finesPaisa,
        Guid? campaignId,
        bool waitsForCheck)
        : base(id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentOutOfRangeException.ThrowIfNegative(finesPaisa);

        if (!parts.AreRight)
        {
            throw new ArgumentException("The parts of the order don't fit together.", nameof(parts));
        }

        (Kind, OrderId, EarnerId, PayerId, FinishedAt) = (kind, orderId, earnerId, payerId, finishedAt);
        (IsCash, Parts, FinesPaisa, CampaignId) = (isCash, parts, finesPaisa, campaignId);
        Check = waitsForCheck ? OrderCheck.Waiting : OrderCheck.None;
    }

    private FinishedOrder()
    {
    }

    public string Kind { get; private set; } = string.Empty;

    public Guid OrderId { get; private set; }

    public Guid EarnerId { get; private set; }

    public Guid PayerId { get; private set; }

    public DateTimeOffset FinishedAt { get; private set; }

    public bool IsCash { get; private set; }

    public Parts Parts { get; private set; } = new(0, 0, 0, 0, 0);

    public long FinesPaisa { get; private set; }

    public Guid? CampaignId { get; private set; }

    public OrderCheck Check { get; private set; }

    public DateTimeOffset? BookedAt { get; private set; }

    public Guid? PayoutId { get; private set; }

    public long Due => IsCash || Check == OrderCheck.Refused ? 0 : Parts.OfPayer + FinesPaisa;

    public bool MayBeBooked => BookedAt is null && Check is OrderCheck.None or OrderCheck.Cleared;

    public bool Decide(bool isReal)
    {
        if (Check != OrderCheck.Waiting)
        {
            return false;
        }

        Check = isReal ? OrderCheck.Cleared : OrderCheck.Refused;
        return true;
    }

    public void Book(DateTimeOffset now) => BookedAt ??= now;

    public void PayWith(Guid? payout) => PayoutId = payout;

    public IReadOnlyList<Movement> MakeMovements()
    {
        var earner = new Pot(Purpose.OwedToPerson, EarnerId);
        var owes = new Pot(Purpose.OwedByPerson, EarnerId);
        List<Movement> movements =
        [
            new(earner, new Pot(Purpose.CampaignCost, CampaignId), Parts.CompanyPart),
            new(earner, new Pot(Purpose.Fines), Parts.FineCredit),
            new(new Pot(Purpose.Cuts), IsCash ? owes : earner, Parts.Fee),
        ];

        if (!IsCash)
        {
            movements.Add(new(earner, new Pot(Purpose.Orders), Parts.OfPayer));
        }

        return movements;
    }
}
