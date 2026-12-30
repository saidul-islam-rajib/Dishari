using Platform.Payments.Domain.Book;

namespace Platform.Payments.Tests.Book;

public sealed class BookingTests
{
    private static readonly Guid _rider = Guid.NewGuid();
    private static readonly Pot _owed = new(Purpose.OwedToPerson, _rider);
    private static readonly Pot _cost = new(Purpose.CampaignCost);
    private static readonly Pot _sales = new(Purpose.Sales);

    [Fact]
    public void Every_movement_has_two_equal_sides()
    {
        var booking = Book(new Movement(_owed, _cost, 20_000));

        booking.Lines.Select(line => (line.Pot, line.Paisa)).ShouldBe([(_owed, -20_000), (_cost, 20_000)]);
    }

    [Fact]
    public void Movements_on_the_same_pot_become_one_line()
    {
        var booking = Book(new Movement(_owed, _cost, 100), new Movement(_owed, _sales, 50), new Movement(_sales, _cost, 50));

        booking.Lines.Select(line => (line.Pot, line.Paisa)).ShouldBe([(_owed, -150), (_cost, 150)]);
    }

    [Fact]
    public void Nothing_moved_leaves_no_line()
    {
        Book(new Movement(_owed, _cost, 0)).Lines.ShouldBeEmpty();
        Book(new Movement(_sales, _sales, 5)).Lines.ShouldBeEmpty();
        Book().Lines.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(Booking.Most + 1)]
    [InlineData(long.MaxValue)]
    [InlineData(long.MinValue)]
    public void An_impossible_amount_is_refused(long paisa) =>
        Should.Throw<ArgumentOutOfRangeException>(() => Book(new Movement(_owed, _cost, paisa)));

    [Fact]
    public void Money_of_a_person_needs_the_person_and_our_own_has_none()
    {
        Should.Throw<ArgumentException>(() => Book(new Movement(new Pot(Purpose.OwedToPerson), _cost, 1)));
        Should.Throw<ArgumentException>(() => Book(new Movement(_cost, new Pot(Purpose.OwedByPerson), 1)));
        Should.Throw<ArgumentException>(() => Book(new Movement(new Pot(Purpose.Sales, _rider), _cost, 1)));
        Book(new Movement(_owed, new Pot(Purpose.CampaignCost, Guid.NewGuid()), 1)).Lines.Count.ShouldBe(2);
    }

    [Fact]
    public void A_booking_names_what_it_is_for() =>
        Should.Throw<ArgumentException>(() => new Booking(
            new BookingId(Guid.NewGuid()), new Subject(" ", Guid.NewGuid()), BookingKind.Paid, DateTimeOffset.UtcNow));

    private static Booking Book(params Movement[] movements) => new(
        new BookingId(Guid.NewGuid()), new Subject("trip", Guid.NewGuid()), BookingKind.Earned, DateTimeOffset.UtcNow, movements);
}
