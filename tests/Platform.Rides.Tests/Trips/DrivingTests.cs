using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Dangers;
using Platform.Persistence;
using Platform.Rides.Application;
using Platform.Rides.Application.Offers;
using Platform.Rides.Application.Trips;
using Platform.Rides.Application.Work;
using Platform.Rides.Domain.Offers;
using Platform.Rides.Domain.Prices;
using Platform.Rides.Domain.Trips;
using Platform.Rides.Domain.Work;
using Platform.Rides.Infrastructure.Persistence;
using Platform.Rides.Tests.Running;
using Platform.Testing;
using static Platform.Rides.Tests.Running.Rides;

namespace Platform.Rides.Tests.Trips;

public sealed class DrivingTests(Containers containers)
{
    private const string Trips = "/trips";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_ride_goes_from_the_accept_to_the_paid_end()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await AcceptedAsync(app);

        var seen = (await rider.SeeAsync<RiderTripAnswer>(WorkPath)).Trip.ShouldNotBeNull();
        seen.Stops[0].Place.ShouldBe(Town.Pickup);
        (seen.TotalPaisa, seen.EarnPaisa).ShouldBe((trip.TotalPaisa, trip.TotalPaisa - seen.FeePaisa));
        (await rider.DoAsync<RiderTrip>($"{WorkPath}/arrive", new ArriveAtPickup(trip.Id, null))).State.ShouldBe(TripState.Arrived);
        (await rider.DoAsync<RiderTrip>($"{WorkPath}/start", new StartTrip(trip.Id, await CodeAsync(customer, trip.Id), null))).State
            .ShouldBe(TripState.Riding);
        var finished = await rider.DoAsync<RiderTrip>($"{WorkPath}/finish", new FinishTrip(trip.Id, Town.Goal, null));
        (finished.State, finished.TotalPaisa, finished.Stops.Count).ShouldBe((TripState.Finished, trip.TotalPaisa, 0));
        finished.Ending!.Reason.ShouldBe(EndReason.Arrived);

        (await rider.TryAsync($"{Trips}/cash", new ConfirmCash(trip.Id))).ShouldBeEmpty();
        (await rider.TryAsync($"{Trips}/cash", new ConfirmCash(trip.Id))).ShouldBeEmpty();
        (await SeeAsync(customer, trip.Id)).State.ShouldBe(TripState.Finished);
        (await customer.TryAsync($"{Trips}/cash", new ConfirmCash(trip.Id))).ShouldBeEmpty();
        (await SeeAsync(customer, trip.Id)).State.ShouldBe(TripState.Closed);
        (await rider.SeeAsync<RiderTripAnswer>(WorkPath)).Trip.ShouldBeNull();
        (await app.UseAsync(services => services.GetRequiredService<RidesContext>().Set<Customer>().SingleAsync(Token))).Rides.ShouldBe(1);
    }

    [Fact]
    public async Task Every_step_sent_again_changes_nothing()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await RidingAsync(app);
        var version = (await SeeAsync(customer, trip.Id)).Version;

        await rider.DoAsync<RiderTrip>($"{WorkPath}/start", new StartTrip(trip.Id, "0", null));
        (await SeeAsync(customer, trip.Id)).Version.ShouldBe(version);
        var first = await rider.DoAsync<RiderTrip>($"{WorkPath}/finish", new FinishTrip(trip.Id, Town.Goal, null));
        var second = await rider.DoAsync<RiderTrip>($"{WorkPath}/finish", new FinishTrip(trip.Id, Town.Pickup, null));
        second.Version.ShouldBe(first.Version);
        (await rider.TryAsync($"{WorkPath}/arrive", new ArriveAtPickup(trip.Id, null))).ShouldBe([TripErrorCodes.StateChanged]);
        (await rider.TryAsync($"{WorkPath}/start", new StartTrip(trip.Id, "0", null))).ShouldBe([TripErrorCodes.StateChanged]);
        (await customer.TryAsync($"{Trips}/another-rider", new TakeAnotherRider(trip.Id))).ShouldBe([TripErrorCodes.StateChanged]);
        (await customer.TryAsync($"{Trips}/new-code", new RenewTripCode(trip.Id))).ShouldBe([TripErrorCodes.StateChanged]);
    }

    [Fact]
    public async Task Steps_that_a_phone_sends_late_keep_their_real_time()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await AcceptedAsync(app);
        var code = await CodeAsync(customer, trip.Id);
        var accepted = (await rider.SeeAsync<RiderTripAnswer>(WorkPath)).Trip!.AcceptedAt!.Value;
        app.Clock.Move(TimeSpan.FromMinutes(40));

        (await rider.DoAsync<RiderTrip>($"{WorkPath}/arrive", new ArriveAtPickup(trip.Id, accepted.AddMinutes(5)))).ArrivedAt
            .ShouldBe(accepted.AddMinutes(5));
        var started = await rider.DoAsync<RiderTrip>($"{WorkPath}/start", new StartTrip(trip.Id, code, accepted.AddMinutes(7)));

        started.StartedAt.ShouldBe(accepted.AddMinutes(7));
        started.TotalPaisa.ShouldBe(trip.TotalPaisa);
    }

    [Fact]
    public async Task A_phone_with_a_wrong_clock_cannot_move_a_step_before_the_last_one_or_into_the_future()
    {
        await using var app = new RidesApp(containers);
        var (_, rider, trip) = await AcceptedAsync(app);
        var accepted = (await rider.SeeAsync<RiderTripAnswer>(WorkPath)).Trip!.AcceptedAt!.Value;

        (await rider.DoAsync<RiderTrip>($"{WorkPath}/arrive", new ArriveAtPickup(trip.Id, accepted.AddDays(-1)))).ArrivedAt!.Value
            .ShouldBe(accepted, TimeSpan.FromMilliseconds(1));
        var (_, other, second) = await AcceptedAsync(app);
        (await other.DoAsync<RiderTrip>($"{WorkPath}/arrive", new ArriveAtPickup(second.Id, accepted.AddDays(1)))).ArrivedAt!.Value
            .ShouldBeLessThan(accepted.AddHours(1));
    }

    [Fact]
    public async Task Long_waiting_costs_the_set_price_and_no_more()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await AcceptedAsync(app);
        await rider.DoAsync<RiderTrip>($"{WorkPath}/arrive", new ArriveAtPickup(trip.Id, null));
        app.Clock.Move(TimeSpan.FromMinutes(8) + TimeSpan.FromSeconds(1));

        await DriveOffAsync(customer, rider, trip.Id);

        var seen = await SeeAsync(customer, trip.Id);
        seen.Parts.ShouldContain(new PricePart(PricePartKind.Waiting, 600));
        seen.TotalPaisa.ShouldBe(trip.TotalPaisa + 600);
    }

    [Fact]
    public async Task A_code_that_is_wrong_too_often_is_locked_until_the_customer_gets_a_new_one()
    {
        await using var app = new RidesApp(containers);
        await Town.SetAsync(app, RideSettings.CodeTries, "2");
        await Town.SetAsync(app, RideSettings.MostNewCodes, "1");
        var (customer, rider, trip) = await AcceptedAsync(app);
        await rider.DoAsync<RiderTrip>($"{WorkPath}/arrive", new ArriveAtPickup(trip.Id, null));
        var code = await CodeAsync(customer, trip.Id);

        (await rider.TryAsync($"{WorkPath}/start", new StartTrip(trip.Id, "wrong", null))).ShouldBe([TripErrorCodes.WrongCode]);
        (await rider.TryAsync($"{WorkPath}/start", new StartTrip(trip.Id, "wrong", null))).ShouldBe([TripErrorCodes.CodeLocked]);
        (await rider.TryAsync($"{WorkPath}/start", new StartTrip(trip.Id, code, null))).ShouldBe([TripErrorCodes.CodeLocked]);
        (await customer.DoAsync<CustomerTrip>($"{Trips}/new-code", new RenewTripCode(trip.Id))).Code.ShouldNotBeNull();
        await DriveOffAsync(customer, rider, trip.Id);
        (await customer.TryAsync($"{Trips}/new-code", new RenewTripCode(trip.Id))).ShouldBe([TripErrorCodes.NoMoreCodes]);
    }

    [Fact]
    public async Task The_start_code_does_not_end_a_ride_early()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await AcceptedAsync(app);
        await rider.DoAsync<RiderTrip>($"{WorkPath}/arrive", new ArriveAtPickup(trip.Id, null));
        var old = await CodeAsync(customer, trip.Id);
        await DriveOffAsync(customer, rider, trip.Id);
        var fresh = await CodeAsync(customer, trip.Id);
        var place = new Place(10.06, 10.065);

        (await rider.TryAsync($"{WorkPath}/finish", new FinishTrip(trip.Id, place, null))).ShouldBe([TripErrorCodes.FarFromGoal]);
        (await rider.TryAsync($"{WorkPath}/end-early", new EndTripEarly(trip.Id, EndReason.Breakdown, place, null, null)))
            .ShouldBe([TripErrorCodes.CodeNeeded]);

        if (old != fresh)
        {
            (await rider.TryAsync($"{WorkPath}/end-early", new EndTripEarly(trip.Id, EndReason.Breakdown, place, old, null)))
                .ShouldBe([TripErrorCodes.WrongCode]);
        }

        var ended = await rider.DoAsync<RiderTrip>($"{WorkPath}/end-early", new EndTripEarly(trip.Id, EndReason.Breakdown, place, fresh, null));
        ended.TotalPaisa.ShouldBeInRange((trip.TotalPaisa / 2) - 100, (trip.TotalPaisa / 2) + 100);
        (ended.Ending!.Reason, ended.Ending.NeedsLook, ended.Ending.By).ShouldBe((EndReason.Breakdown, false, TripPerson.Rider));
        ended.FeePaisa.ShouldBeLessThanOrEqualTo(ended.TotalPaisa);
    }

    [Theory]
    [InlineData(EndReason.Accident)]
    [InlineData(EndReason.Unsafe)]
    public async Task A_danger_ends_a_ride_without_a_code_and_a_person_looks_at_it(EndReason reason)
    {
        await using var app = new RidesApp(containers);
        var (_, rider, trip) = await RidingAsync(app);

        var ended = await rider.DoAsync<RiderTrip>($"{WorkPath}/end-early", new EndTripEarly(trip.Id, reason, Town.Pickup, null, null));

        (ended.State, ended.TotalPaisa, ended.FeePaisa, ended.Ending!.NeedsLook).ShouldBe((TripState.Finished, 0, 0, true));
    }

    [Fact]
    public async Task A_customer_may_get_off_early_and_pays_at_least_the_start_price()
    {
        await using var app = new RidesApp(containers);
        var (customer, _, trip) = await RidingAsync(app);

        var ended = await customer.DoAsync<CustomerTrip>($"{Trips}/end", new EndOwnTrip(trip.Id, EndReason.CustomerWish, Town.Pickup, null));

        ended.Ending!.TotalPaisa.ShouldBe(Town.Details.StartPaisa);
        (await customer.TryAsync($"{Trips}/end", new EndOwnTrip(trip.Id, EndReason.Arrived, Town.Pickup, null))).ShouldBe([RequestErrorCodes.WrongFormat]);
    }

    [Fact]
    public async Task Strangers_and_the_wrong_side_change_nothing()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await AcceptedAsync(app);
        using var stranger = app.SignInWithAccount(out _);

        foreach (var person in new[] { stranger, customer })
        {
            (await person.TryAsync($"{WorkPath}/arrive", new ArriveAtPickup(trip.Id, null))).ShouldBe([TripErrorCodes.Unknown]);
            (await person.TryAsync($"{WorkPath}/start", new StartTrip(trip.Id, "1", null))).ShouldBe([TripErrorCodes.Unknown]);
            (await person.TryAsync($"{WorkPath}/finish", new FinishTrip(trip.Id, Town.Goal, null))).ShouldBe([TripErrorCodes.Unknown]);
        }

        (await stranger.TryAsync($"{Trips}/cash", new ConfirmCash(trip.Id))).ShouldBe([TripErrorCodes.Unknown]);
        (await rider.TryAsync($"{Trips}/cash", new ConfirmCash(trip.Id))).ShouldBe([TripErrorCodes.NoCash]);
        (await rider.TryAsync($"{Trips}/another-rider", new TakeAnotherRider(trip.Id))).ShouldBe([TripErrorCodes.Unknown]);
        (await rider.TryAsync($"{WorkPath}/arrive", new ArriveAtPickup(Guid.NewGuid(), null))).ShouldBe([TripErrorCodes.Unknown]);
        (await rider.TryAsync($"{WorkPath}/finish", new FinishTrip(trip.Id, new Place(200, 0), null))).ShouldBe([RequestErrorCodes.OutOfRange]);
    }

    [Fact]
    public async Task A_customer_gets_another_rider_at_the_same_price_but_not_too_early_or_too_often()
    {
        await using var app = new RidesApp(containers);
        await Town.SetAsync(app, RideSettings.MostRiders, "2");
        var (customer, first, trip) = await AcceptedAsync(app, Farther);
        (await customer.TryAsync($"{Trips}/another-rider", new TakeAnotherRider(trip.Id))).ShouldBe([TripErrorCodes.TooEarly]);
        app.Clock.Move(TimeSpan.FromMinutes(4));

        var again = await customer.DoAsync<CustomerTrip>($"{Trips}/another-rider", new TakeAnotherRider(trip.Id));
        (again.State, again.RiderId, again.TotalPaisa).ShouldBe((TripState.Searching, null, trip.TotalPaisa));
        (await first.SeeAsync<RiderTripAnswer>(WorkPath)).Trip.ShouldBeNull();
        (await first.TryAsync($"{WorkPath}/arrive", new ArriveAtPickup(trip.Id, null))).ShouldBe([TripErrorCodes.Unknown]);
        await LookAsync(app);
        (await first.SeeAsync<OfferAnswer>(OfferPath)).Offer.ShouldBeNull();

        var (second, account) = await AddRiderAsync(app, Near);
        await AcceptAsync(app, second);
        (await SeeAsync(customer, trip.Id)).RiderId.ShouldBe(account);
        app.Clock.Move(TimeSpan.FromMinutes(4));
        (await customer.TryAsync($"{Trips}/another-rider", new TakeAnotherRider(trip.Id))).ShouldBe([TripErrorCodes.NoMoreRiders]);
    }

    [Fact]
    public async Task A_late_rider_is_replaced_only_by_a_closer_one_and_only_when_it_is_wished()
    {
        await using var app = new RidesApp(containers);
        var (customer, late, trip) = await AcceptedAsync(app, Farther, new TripWishes { Rematches = true });
        app.Clock.Move(TimeSpan.FromMinutes(30));
        await AddRiderAsync(app, new Place(10.065, 10.05));
        await LookAsync(app);
        (await ListWaitingAsync(app)).ShouldBeEmpty();

        var (closer, account) = await AddRiderAsync(app, Near);
        await LookAsync(app);
        (await SeeAsync(customer, trip.Id)).State.ShouldBe(TripState.Accepted);
        var offer = (await closer.SeeAsync<OfferAnswer>(OfferPath)).Offer!;
        await closer.DoAsync<TripAnswer>(OfferPath, new AnswerOffer(offer.Id, true));

        var seen = await SeeAsync(customer, trip.Id);
        (seen.State, seen.RiderId, seen.TotalPaisa).ShouldBe((TripState.Accepted, account, trip.TotalPaisa));
        (await late.SeeAsync<RiderTripAnswer>(WorkPath)).Trip.ShouldBeNull();
    }

    [Fact]
    public async Task Without_the_wish_a_late_rider_stays_and_an_arrived_one_is_never_replaced()
    {
        await using var app = new RidesApp(containers);
        await AcceptedAsync(app, Farther);
        var (_, rider, trip) = await AcceptedAsync(app, Farther, new TripWishes { Rematches = true });
        app.Clock.Move(TimeSpan.FromMinutes(30));
        var (closer, _) = await AddRiderAsync(app, Near);
        await LookAsync(app);
        var offer = (await closer.SeeAsync<OfferAnswer>(OfferPath)).Offer!;
        await rider.DoAsync<RiderTrip>($"{WorkPath}/arrive", new ArriveAtPickup(trip.Id, null));

        (await closer.TryAsync(OfferPath, new AnswerOffer(offer.Id, true))).ShouldBe([OfferErrorCodes.Gone]);
        app.Clock.Move(TimeSpan.FromMinutes(1));
        await LookAsync(app);
        (await closer.SeeAsync<OfferAnswer>(OfferPath)).Offer.ShouldBeNull();
    }

    [Fact]
    public async Task A_rider_met_on_the_street_drives_after_their_code_is_typed()
    {
        await using var app = new RidesApp(containers);
        using var customer = await StartAsync(app);
        var (rider, account) = await AddRiderAsync(app, Near);
        var shown = await rider.DoAsync<ShownStreetCode>("/work/street-code", new ShowStreetCode());
        var booking = Customers.Book(await customer.AskAsync()) with { RiderCode = shown.Code };

        (await customer.TryAsync(Trips, booking with { RiderCode = "none" })).ShouldBe([TripErrorCodes.UnknownRider]);
        var trip = await customer.DoAsync<CustomerTrip>(Trips, booking);

        (trip.State, trip.RiderId).ShouldBe((TripState.Arrived, account));
        await DriveOffAsync(customer, rider, trip.Id);
        (await rider.TryAsync("/work/street-code", new ShowStreetCode())).ShouldBe([WorkErrorCodes.NotFree]);
        using var other = app.SignInCustomer(out _);
        (await other.TryAsync(Trips, Customers.Book(await other.AskAsync()) with { RiderCode = shown.Code })).ShouldBe([TripErrorCodes.UnknownRider]);
    }

    [Fact]
    public async Task An_old_street_code_and_the_code_of_an_offline_rider_are_not_good()
    {
        await using var app = new RidesApp(containers);
        using var customer = await StartAsync(app);
        var (rider, _) = await AddRiderAsync(app, Near);
        var old = await rider.DoAsync<ShownStreetCode>("/work/street-code", new ShowStreetCode());
        app.Clock.Move(TimeSpan.FromMinutes(11));
        (await customer.TryAsync(Trips, Customers.Book(await customer.AskAsync()) with { RiderCode = old.Code })).ShouldBe([TripErrorCodes.UnknownRider]);

        var fresh = await rider.DoAsync<ShownStreetCode>("/work/street-code", new ShowStreetCode());
        await rider.DoAsync<OwnWork>("/work/offline", new GoOffline());
        (await customer.TryAsync(Trips, Customers.Book(await customer.AskAsync()) with { RiderCode = fresh.Code })).ShouldBe([TripErrorCodes.UnknownRider]);
    }

    [Fact]
    public async Task A_cash_ride_closes_by_itself_after_the_rider_got_the_cash()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await RidingAsync(app);
        await rider.DoAsync<RiderTrip>($"{WorkPath}/finish", new FinishTrip(trip.Id, Town.Goal, null));
        app.Clock.Move(TimeSpan.FromHours(25));
        await CleanAsync(app);
        (await SeeAsync(customer, trip.Id)).State.ShouldBe(TripState.Finished);
        (await rider.TryAsync($"{Trips}/cash", new ConfirmCash(trip.Id))).ShouldBeEmpty();
        await CleanAsync(app);
        (await SeeAsync(customer, trip.Id)).State.ShouldBe(TripState.Finished);

        app.Clock.Move(TimeSpan.FromHours(25));
        await CleanAsync(app);

        (await SeeAsync(customer, trip.Id)).State.ShouldBe(TripState.Closed);
        (await customer.TryAsync($"{Trips}/cash", new ConfirmCash(trip.Id))).ShouldBeEmpty();
        (await SeeAsync(customer, trip.Id)).State.ShouldBe(TripState.Closed);
    }

    private static async Task<(HttpClient Customer, HttpClient Rider, CustomerTrip Trip)> AcceptedAsync(
        RidesApp app, Place? place = null, TripWishes? wishes = null)
    {
        var customer = await StartAsync(app);
        var (rider, _) = await AddRiderAsync(app, place ?? Near);
        var trip = await customer.DoAsync<CustomerTrip>(Trips, Customers.Book(await customer.AskAsync()) with { Wishes = wishes });
        await AcceptAsync(app, rider);
        return (customer, rider, trip);
    }

    private static async Task<(HttpClient Customer, HttpClient Rider, CustomerTrip Trip)> RidingAsync(RidesApp app)
    {
        var (customer, rider, trip) = await AcceptedAsync(app);
        await rider.DoAsync<RiderTrip>($"{WorkPath}/arrive", new ArriveAtPickup(trip.Id, null));
        await DriveOffAsync(customer, rider, trip.Id);
        return (customer, rider, trip);
    }

    private static async Task DriveOffAsync(HttpClient customer, HttpClient rider, Guid trip) =>
        (await rider.DoAsync<RiderTrip>($"{WorkPath}/start", new StartTrip(trip, await CodeAsync(customer, trip), null))).State.ShouldBe(TripState.Riding);

    private static async Task<string> CodeAsync(HttpClient customer, Guid trip) => (await SeeAsync(customer, trip)).Code!;

    private static Task<CustomerTrip> SeeAsync(HttpClient customer, Guid trip) => customer.SeeAsync<CustomerTrip>($"{Trips}/{trip}");

    private static Task<List<Offer>> ListWaitingAsync(RidesApp app) => app.UseAsync(services =>
        services.GetRequiredService<RidesContext>().Set<Offer>().Where(offer => offer.State == OfferState.Waiting).ToListAsync(Token));

    private static Task<bool> CleanAsync(RidesApp app) => app.UseAsync(async services =>
    {
        foreach (var cleaner in services.GetServices<ICleaner>())
        {
            await cleaner.CleanAsync(Token);
        }

        return true;
    });
}
