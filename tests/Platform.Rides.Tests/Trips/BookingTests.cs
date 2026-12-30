using System.Collections;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Contacts;
using Platform.Identity.Contracts.Events;
using Platform.Rides.Application;
using Platform.Rides.Application.Access;
using Platform.Rides.Application.Areas;
using Platform.Rides.Application.Prices;
using Platform.Rides.Application.Trips;
using Platform.Rides.Domain.Trips;
using Platform.Rides.Infrastructure.OwnParts;
using Platform.Rides.Infrastructure.Persistence;
using Platform.Rides.Infrastructure.Trips;
using Platform.Rides.Tests.Running;
using Platform.Testing;

namespace Platform.Rides.Tests.Trips;

public sealed class BookingTests(Containers containers)
{
    private const string Path = "/trips";
    private const string Checks = "/admin/ride-checks";

    private static readonly string[] _parts = ["work", "customer", "rides", "askedPrices"];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_booking_costs_exactly_the_shown_price()
    {
        await using var app = new RidesApp(containers);
        using var team = app.SignInTeam();
        await Town.OpenAsync(app, team);
        using var customer = app.SignInCustomer(out _);
        var quote = await customer.AskAsync();
        var booking = Customers.Book(quote) with
        {
            StopNames = [" Home ", null],
            Wishes = new TripWishes(true, PickupWay.Wait, " Blue gate ", true),
        };

        var trip = await customer.DoAsync<CustomerTrip>(Path, booking);

        (trip.State, trip.TotalPaisa, trip.PayWay).ShouldBe((TripState.Searching, quote.Choices[0].TotalPaisa, PayWay.Cash));
        trip.Parts.ShouldBe(quote.Choices[0].Parts);
        trip.Stops.Select(stop => stop.Name).ShouldBe(["Home", null]);
        trip.Wishes.ShouldBe(new TripWishes(true, PickupWay.Wait, "Blue gate", true));
        (trip.SearchUntil - trip.BookedAt).ShouldBe(TimeSpan.FromSeconds(60));
        (await customer.SeeAsync<CustomerTrip>($"{Path}/{trip.Id}")).State.ShouldBe(TripState.Searching);
        (await customer.SeeAsync<IReadOnlyList<CustomerTrip>>($"{Path}/open")).ShouldHaveSingleItem().Id.ShouldBe(trip.Id);
    }

    [Fact]
    public async Task The_same_booking_sent_twice_makes_one_ride()
    {
        await using var app = new RidesApp(containers);
        using var team = app.SignInTeam();
        await Town.OpenAsync(app, team);
        using var customer = app.SignInCustomer(out _);
        using var other = app.SignInCustomer(out _);
        var booking = Customers.Book(await customer.AskAsync());

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => customer.DoAsync<CustomerTrip>(Path, booking)));

        answers.ShouldAllBe(trip => trip.Id == booking.Id && trip.Version == 1);
        (await customer.SeeAsync<IReadOnlyList<CustomerTrip>>($"{Path}/open")).Count.ShouldBe(1);
        (await other.TryAsync(Path, booking)).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
        (await other.TrySeeAsync($"{Path}/{booking.Id}")).ShouldBe([TripErrorCodes.Unknown]);
        (await other.TryAsync($"{Path}/stop-search", new StopSearch(booking.Id))).ShouldBe([TripErrorCodes.Unknown]);
        (await other.TryAsync(Path, booking with { Id = Guid.CreateVersion7() })).ShouldBe([TripErrorCodes.UnknownPrice]);
    }

    [Fact]
    public async Task An_old_or_used_price_books_nothing()
    {
        await using var app = new RidesApp(containers);
        using var team = app.SignInTeam();
        await Town.OpenAsync(app, team);
        using var customer = app.SignInCustomer(out _);
        var quote = await customer.AskAsync();
        var booking = Customers.Book(quote);
        (await customer.TryAsync(Path, booking with { Choice = "Rocket.Normal" })).ShouldBe([TripErrorCodes.UnknownPrice]);
        await customer.DoAsync<CustomerTrip>(Path, booking);
        await customer.DoAsync<CustomerTrip>($"{Path}/stop-search", new StopSearch(booking.Id));
        (await customer.TryAsync(Path, booking with { Id = Guid.CreateVersion7() })).ShouldBe([TripErrorCodes.OldPrice]);
        var late = Customers.Book(await customer.AskAsync());
        app.Clock.Move(TimeSpan.FromMinutes(5));
        (await customer.TryAsync(Path, late)).ShouldBe([TripErrorCodes.OldPrice]);
    }

    [Fact]
    public async Task A_search_is_stopped_without_harm_and_once()
    {
        await using var app = new RidesApp(containers);
        using var team = app.SignInTeam();
        await Town.OpenAsync(app, team);
        using var customer = app.SignInCustomer(out _);
        var trip = await customer.BookAsync();
        (await customer.DoAsync<CustomerTrip>($"{Path}/stop-search", new StopSearch(trip.Id))).State.ShouldBe(TripState.Cancelled);
        (await customer.DoAsync<CustomerTrip>($"{Path}/stop-search", new StopSearch(trip.Id))).Version.ShouldBe(2);
        (await customer.SeeAsync<IReadOnlyList<CustomerTrip>>($"{Path}/open")).ShouldBeEmpty();
        (await customer.TryAsync($"{Path}/stop-search", new StopSearch(Guid.NewGuid()))).ShouldBe([TripErrorCodes.Unknown]);
    }

    [Fact]
    public async Task One_ride_for_oneself_and_a_few_for_the_family()
    {
        await using var app = new RidesApp(containers);
        using var team = app.SignInTeam();
        await Town.OpenAsync(app, team);
        await Town.SetAsync(app, RideSettings.MostOpenTrips, "2");
        using var customer = app.SignInCustomer(out _);
        await customer.BookAsync();
        (await customer.TryAsync(Path, Customers.Book(await customer.AskAsync()))).ShouldBe([TripErrorCodes.OpenTrip]);

        var father = Customers.Book(await customer.AskAsync()) with { Traveller = new OtherTraveller(" Invented Father ", "01712345678") };
        (await customer.TryAsync(Path, father with { Traveller = new OtherTraveller("Father", "123") })).ShouldBe([PhoneNumberErrorCodes.Wrong]);
        (await customer.TryAsync(Path, father with { Traveller = new OtherTraveller("", "01712345678") })).ShouldBe([RequestErrorCodes.Required]);
        (await customer.TryAsync(Path, father with { Traveller = new OtherTraveller("Father", null) })).ShouldBe([RequestErrorCodes.Required]);
        (await customer.DoAsync<CustomerTrip>(Path, father)).Traveller.ShouldBe("Invented Father");

        var third = Customers.Book(await customer.AskAsync()) with { Traveller = father.Traveller };
        (await customer.TryAsync(Path, third)).ShouldBe([TripErrorCodes.TooManyTrips]);
        var stored = await app.UseAsync(services => services.GetRequiredService<RidesContext>().Database
            .SqlQuery<string>($"""select traveller::text as "Value" from trips where traveller is not null""").SingleAsync(Token));
        stored.ShouldNotContain("Father");
    }

    [Fact]
    public async Task A_town_that_closed_after_the_price_takes_no_booking()
    {
        await using var app = new RidesApp(containers);
        using var team = app.SignInTeam();
        var area = await Town.OpenAsync(app, team);
        using var customer = app.SignInCustomer(out _);
        var booking = Customers.Book(await customer.AskAsync());
        await team.DoAsync<AreaForTeam>("/admin/ride-areas/pause", new PauseArea(area, "Flood", null, 1, "Rain"));
        (await customer.TryAsync(Path, booking)).ShouldBe([TripErrorCodes.Closed]);
    }

    [Fact]
    public async Task A_booking_needs_a_number_and_right_words()
    {
        await using var app = new RidesApp(containers);
        using var team = app.SignInTeam();
        await Town.OpenAsync(app, team);
        using var nameless = app.SignIn();
        (await nameless.TryAsync(Path, Customers.Book(await nameless.AskAsync()))).ShouldBe([TripErrorCodes.NumberNeeded]);
        using var customer = app.SignInCustomer(out _);
        var right = Customers.Book(await customer.AskAsync());
        (await customer.TryAsync(Path, right with { PayWay = PayWay.Online })).ShouldBe([TripErrorCodes.OnlineOff]);
        (await customer.TryAsync(Path, right with { Id = Guid.Empty })).ShouldBe([RequestErrorCodes.Required]);
        (await customer.TryAsync(Path, right with { Choice = null })).ShouldBe([RequestErrorCodes.Required]);
        (await customer.TryAsync(Path, right with { StopNames = [new string('a', 201)] })).ShouldBe([RequestErrorCodes.TooLong]);
        (await customer.TryAsync(Path, right with { Wishes = new TripWishes(FindMe: new string('a', 101)) })).ShouldBe([RequestErrorCodes.TooLong]);
        (await customer.TryAsync(Path, right)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Looking_longer_is_a_choice()
    {
        await using var app = new RidesApp(containers);
        using var team = app.SignInTeam();
        await Town.OpenAsync(app, team);
        using var patient = app.SignInCustomer(out _);
        using var saver = app.SignInCustomer(out _);
        var trip = await patient.DoAsync<CustomerTrip>(Path, Customers.Book(await patient.AskAsync()) with { Wishes = new TripWishes(KeepsLooking: true) });
        (trip.SearchUntil - trip.BookedAt).ShouldBe(TimeSpan.FromMinutes(15));
        trip = await saver.DoAsync<CustomerTrip>(Path, Customers.Book(await saver.AskAsync()) with { Choice = "Bike.Saver" });
        (trip.SearchUntil - trip.BookedAt).ShouldBe(TimeSpan.FromMinutes(9));
    }

    [Fact]
    public async Task Some_cash_rides_need_a_checked_identity()
    {
        await using var app = new RidesApp(containers);
        using var team = app.SignInTeam();
        await Town.OpenAsync(app, team);
        using var checker = app.SignIn(Permissions.ManageChecks);
        var rule = new CheckRule("New customer, long ride", default, default, 1_000, 3);
        var save = new SaveCheck(Guid.CreateVersion7(), rule, 0, "Safety");
        (await team.TryAsync(Checks, save)).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await checker.TryAsync(Checks, save with { Rule = null })).ShouldBe([RequestErrorCodes.Required]);
        (await checker.TryAsync(Checks, save with { Rule = rule with { Name = "" } })).ShouldBe([RequestErrorCodes.Required]);
        (await checker.TryAsync(Checks, save with { Rule = rule with { RidesBelow = 0 } })).ShouldBe([RequestErrorCodes.OutOfRange]);
        await checker.DoAsync<CheckForTeam>(Checks, save);
        (await checker.TryAsync(Checks, save)).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);

        using var customer = app.SignInCustomer(out var account);
        var booking = Customers.Book(await customer.AskAsync());
        (await customer.TryAsync(Path, booking)).ShouldBe([TripErrorCodes.CheckNeeded]);
        await Town.SetAsync(app, RideSettings.OnlinePayIsOn, "true");
        (await customer.TryAsync(Path, booking with { PayWay = PayWay.Online })).ShouldBeEmpty();
        await customer.DoAsync<CustomerTrip>($"{Path}/stop-search", new StopSearch(booking.Id));

        await app.HearAsync<PersonConsumer, PersonChecked>(new PersonChecked(account, true, null, 1));
        (await customer.TryAsync(Path, Customers.Book(await customer.AskAsync()))).ShouldBeEmpty();

        using var stranger = app.SignInCustomer(out _);
        var second = Customers.Book(await stranger.AskAsync());
        (await stranger.TryAsync(Path, second)).ShouldBe([TripErrorCodes.CheckNeeded]);
        (await checker.DoAsync<CheckForTeam>(Checks, save with { Version = 1, Rule = rule with { LeastPaisa = 9_000_000 } })).Version.ShouldBe(2);
        (await checker.SeeAsync<IReadOnlyList<CheckForTeam>>(Checks)).ShouldHaveSingleItem().Rule.LeastPaisa.ShouldBe(9_000_000);
        (await stranger.TryAsync(Path, second)).ShouldBeEmpty();
        (await checker.TryAsync($"{Checks}/remove", new RemoveCheck(save.Id, "Old"))).ShouldBeEmpty();
        (await checker.TryAsync($"{Checks}/remove", new RemoveCheck(save.Id, "Old"))).ShouldBe([TripErrorCodes.UnknownCase]);
    }

    [Theory]
    [InlineData(22, 0, 5_000, 2, true)]
    [InlineData(3, 59, 5_000, 2, true)]
    [InlineData(4, 0, 5_000, 2, false)]
    [InlineData(12, 0, 5_000, 2, false)]
    [InlineData(23, 0, 4_999, 2, false)]
    [InlineData(23, 0, 5_000, 3, false)]
    public void A_case_looks_at_the_hour_the_price_and_the_earlier_rides(int hour, int minute, long paisa, int rides, bool fits) =>
        new CheckCase(new CheckCaseId(Guid.CreateVersion7()), new CheckRule("Night", new TimeOnly(22, 0), new TimeOnly(4, 0), 5_000, 3))
            .Fits(new TimeOnly(hour, minute), paisa, rides).ShouldBe(fits);

    [Fact]
    public void An_older_message_about_a_person_changes_nothing()
    {
        var customer = new Customer(new CustomerId(Guid.CreateVersion7()));
        customer.Learn(true, true, 2);
        customer.Learn(false, null, 1);
        (customer.IsChecked, customer.IsWoman).ShouldBe((true, true));
        customer.CountRide();
        customer.Rides.ShouldBe(1);
    }

    [Fact]
    public async Task A_closed_account_leaves_no_exact_place_behind()
    {
        await using var app = new RidesApp(containers);
        using var team = app.SignInTeam();
        await Town.OpenAsync(app, team);
        using var customer = app.SignInCustomer(out var account);
        await app.HearAsync<PersonConsumer, PersonChecked>(new PersonChecked(account, true, true, 1));
        await app.LearnRiderAsync(account);
        var trip = await customer.DoAsync<CustomerTrip>(Path, Customers.Book(await customer.AskAsync()) with
        {
            StopNames = ["Home", "Work"],
            Traveller = new OtherTraveller("Father", "01712345678"),
        });
        await app.UseAsync(async services =>
        {
            var parts = await services.GetRequiredService<IOwnParts>().ReadAsync(account, Token);
            foreach (var part in _parts)
            {
                ((IEnumerable)parts[part]).Cast<object>().Count().ShouldBe(1);
            }

            return true;
        });

        await app.HearAsync<LeavingConsumer, AccountDeleted>(new AccountDeleted(account, app.Clock.GetUtcNow()));

        await app.UseAsync(async services =>
        {
            var left = await services.GetRequiredService<RidesContext>().Set<Trip>().SingleAsync(Token);
            left.CustomerId.ShouldBe(Guid.Empty);
            left.Traveller.ShouldBeNull();
            left.Plan.Stops.ShouldAllBe(stop => stop.Name == null);
            left.Plan.Route.Line.ShouldBeEmpty();
            left.Plan.Price.Total().ShouldBe(trip.TotalPaisa);
            var parts = await services.GetRequiredService<IOwnParts>().ReadAsync(account, Token);
            parts.Values.ShouldAllBe(part => !((IEnumerable)part).Cast<object>().Any());
            return true;
        });
    }
}
