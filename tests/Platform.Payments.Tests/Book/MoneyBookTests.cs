using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Book;
using Platform.Payments.Domain.Book;
using Platform.Payments.Infrastructure.Persistence;
using Platform.Payments.Tests.Running;

namespace Platform.Payments.Tests.Book;

public sealed class MoneyBookTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task What_a_person_gets_and_owes_is_the_sum_of_the_book()
    {
        await using var app = new PaymentsApp(containers);
        var (rider, other) = (Guid.NewGuid(), Guid.NewGuid());
        await BookAsync(app, NewSubject(), Earned(rider, 20_000));
        await BookAsync(app, NewSubject(), Earned(rider, 5_000));
        await BookAsync(app, NewSubject(), Earned(other, 700));
        await BookAsync(app, NewSubject(), new Movement(new Pot(Purpose.Cuts), new Pot(Purpose.OwedByPerson, rider), 2_000));

        (await OwedAsync(app, rider)).ShouldBe((25_000, 2_000));
        (await OwedAsync(app, other)).ShouldBe((700, 0));
        (await OwedAsync(app, Guid.NewGuid())).ShouldBe((0, 0));
    }

    [Fact]
    public async Task The_same_thing_is_booked_once()
    {
        await using var app = new PaymentsApp(containers);
        var rider = Guid.NewGuid();
        var trip = NewSubject();

        (await BookAsync(app, trip, Earned(rider, 100))).ShouldBeTrue();
        (await BookAsync(app, trip, Earned(rider, 100))).ShouldBeFalse();

        (await OwedAsync(app, rider)).ShouldBe((100, 0));
    }

    [Fact]
    public async Task Many_copies_at_once_book_it_once()
    {
        await using var app = new PaymentsApp(containers);
        var rider = Guid.NewGuid();
        var trip = NewSubject();
        _ = await OwedAsync(app, rider);

        await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => BookAsync(app, trip, Earned(rider, 100))));

        (await OwedAsync(app, rider)).ShouldBe((100, 0));
    }

    [Fact]
    public async Task Money_that_does_not_move_is_not_booked()
    {
        await using var app = new PaymentsApp(containers);

        (await BookAsync(app, NewSubject(), Earned(Guid.NewGuid(), 0))).ShouldBeFalse();
    }

    [Theory]
    [InlineData("insert into booking_lines (booking_id, number, purpose, paisa) select id, 7, 'Sales', 1 from bookings")]
    [InlineData("insert into bookings (id, subject_kind, subject_id, kind, booked_at) values (gen_random_uuid(), 'trip', gen_random_uuid(), 'Paid', now())")]
    [InlineData("update booking_lines set paisa = paisa * 2")]
    [InlineData("delete from booking_lines")]
    [InlineData("delete from bookings")]
    [InlineData("truncate bookings cascade")]
    public async Task The_database_itself_refuses_a_wrong_book(string command)
    {
        await using var app = new PaymentsApp(containers);
        var rider = Guid.NewGuid();
        await BookAsync(app, NewSubject(), Earned(rider, 100));
        await using var connection = new NpgsqlConnection(app.Database);
        await connection.OpenAsync(Token);
        await using var wrong = new NpgsqlCommand(command, connection);

        (await Should.ThrowAsync<PostgresException>(() => wrong.ExecuteNonQueryAsync(Token))).SqlState
            .ShouldBeOneOf(PostgresErrorCodes.CheckViolation, PostgresErrorCodes.InsufficientPrivilege);
        (await OwedAsync(app, rider)).ShouldBe((100, 0));
    }

    [Fact]
    public async Task Kept_bookings_can_be_read_with_their_lines()
    {
        await using var app = new PaymentsApp(containers);
        var trip = NewSubject();
        await BookAsync(app, trip, Earned(Guid.NewGuid(), Booking.Most));

        var kept = await app.UseAsync(services =>
            services.GetRequiredService<PaymentsContext>().Set<Booking>().AsNoTracking().SingleAsync(Token));

        kept.Subject.ShouldBe(trip);
        kept.Lines.Sum(line => line.Paisa).ShouldBe(0);
        kept.Lines.Max(line => line.Paisa).ShouldBe(Booking.Most);
    }

    private static Subject NewSubject() => new("trip", Guid.NewGuid());

    private static Movement Earned(Guid rider, long paisa) =>
        new(new Pot(Purpose.OwedToPerson, rider), new Pot(Purpose.CampaignCost), paisa);

    private static Task<(long To, long By)> OwedAsync(PaymentsApp app, Guid person) => app.UseAsync(async services =>
    {
        var book = services.GetRequiredService<MoneyBook>();
        return (await book.OwedToAsync(person, Token), await book.OwedByAsync(person, Token));
    });

    private static Task<bool> BookAsync(PaymentsApp app, Subject subject, Movement movement) => app.UseAsync(async services =>
    {
        var book = services.GetRequiredService<MoneyBook>();
        var result = await services.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            async token => Result.Success(await book.BookAsync(subject, BookingKind.Earned, [movement], token) is not null),
            keepChangesOnFailure: false,
            Token);
        return result.Succeeded && result.Value;
    });
}
