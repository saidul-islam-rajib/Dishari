using Platform.Domain;

namespace Platform.Payments.Domain.Book;

public readonly record struct BookingId(Guid Value) : IEntityId<BookingId>
{
    public static BookingId From(Guid value) => new(value);
}

public enum Purpose
{
    Company,
    OnTheWay,
    Orders,
    OwedToPerson,
    OwedByPerson,
    Payouts,
    Sales,
    Cuts,
    Fines,
    CampaignCost,
    Goodwill,
    CompanyCharges,
    OwnMoney,
}

public enum BookingKind
{
    Paid,
    PaidBack,
    Earned,
    Undone,
    Rewarded,
    Fined,
    FineTaken,
    Promised,
    PaidOut,
    Settled,
    Charged,
    Corrected,
}

public sealed record Subject(string Kind, Guid Id);

public readonly record struct Pot(Purpose Purpose, Guid? Owner = null);

public sealed record Movement(Pot Credit, Pot Debit, long Paisa);

public sealed class BookingLine
{
    internal BookingLine(int number, Pot pot, long paisa) =>
        (Number, Purpose, Owner, Paisa) = (number, pot.Purpose, pot.Owner, paisa);

    private BookingLine()
    {
    }

    public int Number { get; private set; }

    public Purpose Purpose { get; private set; }

    public Guid? Owner { get; private set; }

    public long Paisa { get; private set; }

    public Pot Pot => new(Purpose, Owner);
}

public sealed class Booking : AggregateRoot<BookingId>
{
    public const long Most = 100_000_000_000;

    private static readonly HashSet<Purpose> _ofPeople = [Purpose.OwedToPerson, Purpose.OwedByPerson];

    private readonly List<BookingLine> _lines = [];

    public Booking(BookingId id, Subject subject, BookingKind kind, DateTimeOffset at, params IReadOnlyList<Movement> movements)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(subject);
        ArgumentException.ThrowIfNullOrWhiteSpace(subject.Kind);
        ArgumentNullException.ThrowIfNull(movements);

        foreach (var movement in movements)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(movement.Paisa);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(movement.Paisa, Most);
            Require(movement.Credit);
            Require(movement.Debit);
        }

        SubjectKind = subject.Kind;
        SubjectId = subject.Id;
        Kind = kind;
        BookedAt = at;
        _lines.AddRange(movements
            .SelectMany(movement => new[] { (Pot: movement.Credit, Paisa: -movement.Paisa), (Pot: movement.Debit, movement.Paisa) })
            .GroupBy(side => side.Pot, side => side.Paisa)
            .Select(group => (Pot: group.Key, Paisa: group.Sum()))
            .Where(side => side.Paisa != 0)
            .Select((side, number) => new BookingLine(number, side.Pot, side.Paisa)));
    }

    private Booking()
    {
    }

    public string SubjectKind { get; private set; } = string.Empty;

    public Guid SubjectId { get; private set; }

    public BookingKind Kind { get; private set; }

    public DateTimeOffset BookedAt { get; private set; }

    public IReadOnlyList<BookingLine> Lines => _lines;

    public Subject Subject => new(SubjectKind, SubjectId);

    private static void Require(Pot pot)
    {
        if (_ofPeople.Contains(pot.Purpose) != pot.Owner.HasValue && pot.Purpose != Purpose.CampaignCost)
        {
            throw new ArgumentException($"{pot.Purpose} is booked with the wrong owner.", nameof(pot));
        }
    }
}
