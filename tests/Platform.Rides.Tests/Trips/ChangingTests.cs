using Platform.Dangers;
using Platform.Rides.Application;
using Platform.Rides.Application.Offers;
using Platform.Rides.Application.Prices;
using Platform.Rides.Application.Trips;
using Platform.Rides.Domain.Prices;
using Platform.Rides.Domain.Trips;
using Platform.Rides.Tests.Running;
using Platform.Testing;
using static Platform.Rides.Tests.Running.Rides;

namespace Platform.Rides.Tests.Trips;

public sealed class ChangingTests(Containers containers)
{
    private static readonly Place _farGoal = new(10.09, 10.09);
    private static readonly Place _nearGoal = new(10.055, 10.055);
    private static readonly Place _otherPickup = new(10.056, 10.05);

    [Fact]
    public async Task Price_and_way_change_together_when_the_rider_agrees()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await RidingAsync(app);
        var quote = await AskAsync(customer, Town.Pickup, _nearGoal, _farGoal);

        var asked = await ChangeAsync(customer, trip.Id, quote.Id);
        (asked.TotalPaisa, asked.Stops.Count, asked.Change!.State).ShouldBe((trip.TotalPaisa, 2, ChangeState.Asked));
        var seen = (await rider.SeeAsync<RiderTripAnswer>(WorkPath)).Trip!;
        (seen.Change!.TotalPaisa, seen.Change.Stops.Count, seen.TotalPaisa).ShouldBe((quote.Choices[0].TotalPaisa, 3, trip.TotalPaisa));

        var changed = await rider.DoAsync<RiderTrip>($"{WorkPath}/change", new AnswerChange(trip.Id, quote.Id, true));
        (changed.State, changed.TotalPaisa, changed.Stops.Count, changed.Change).ShouldBe((TripState.Riding, quote.Choices[0].TotalPaisa, 3, null));
        (await rider.DoAsync<RiderTrip>($"{WorkPath}/change", new AnswerChange(trip.Id, quote.Id, true))).Version.ShouldBe(changed.Version);
        (await ChangeAsync(customer, trip.Id, quote.Id)).Version.ShouldBe(changed.Version);
        (await rider.TryAsync($"{WorkPath}/finish", new FinishTrip(trip.Id, Town.Goal, null))).ShouldBe([TripErrorCodes.FarFromGoal]);
        (await rider.DoAsync<RiderTrip>($"{WorkPath}/finish", new FinishTrip(trip.Id, _farGoal, null))).TotalPaisa.ShouldBe(quote.Choices[0].TotalPaisa);
    }

    [Fact]
    public async Task A_shorter_way_costs_less()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await RidingAsync(app);
        var quote = await AskAsync(customer, Town.Pickup, _nearGoal);
        await ChangeAsync(customer, trip.Id, quote.Id);

        (await rider.DoAsync<RiderTrip>($"{WorkPath}/change", new AnswerChange(trip.Id, quote.Id, true))).TotalPaisa.ShouldBeLessThan(trip.TotalPaisa);
    }

    [Fact]
    public async Task A_refused_change_leaves_the_ride_as_it_was()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await RidingAsync(app);
        var quote = await AskAsync(customer, Town.Pickup, _farGoal);
        await ChangeAsync(customer, trip.Id, quote.Id);

        await rider.DoAsync<RiderTrip>($"{WorkPath}/change", new AnswerChange(trip.Id, quote.Id, false));
        await rider.DoAsync<RiderTrip>($"{WorkPath}/change", new AnswerChange(trip.Id, quote.Id, false));

        var seen = await SeeAsync(customer, trip.Id);
        (seen.Change!.State, seen.TotalPaisa, seen.Stops[^1].Place).ShouldBe((ChangeState.Refused, trip.TotalPaisa, Town.Goal));
        (await rider.TryAsync($"{WorkPath}/change", new AnswerChange(trip.Id, quote.Id, true))).ShouldBe([TripErrorCodes.ChangeGone]);
        (await customer.TryAsync($"{TripPath}/another-rider", new TakeAnotherRider(trip.Id))).ShouldBe([TripErrorCodes.StateChanged]);
        (await customer.DoAsync<CustomerTrip>($"{TripPath}/drop-change", new DropChange(trip.Id))).Change.ShouldBeNull();
        (await rider.DoAsync<RiderTrip>($"{WorkPath}/finish", new FinishTrip(trip.Id, Town.Goal, null))).TotalPaisa.ShouldBe(trip.TotalPaisa);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Without_a_yes_the_customer_takes_another_rider_with_the_new_way_at_once(bool answers)
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await AcceptedAsync(app);
        await rider.DoAsync<RiderTrip>($"{WorkPath}/arrive", new ArriveAtPickup(trip.Id, null));
        var quote = await AskAsync(customer, Town.Pickup, _farGoal);
        await ChangeAsync(customer, trip.Id, quote.Id);
        (await customer.TryAsync($"{TripPath}/another-rider", new TakeAnotherRider(trip.Id))).ShouldBe([TripErrorCodes.StateChanged]);

        if (answers)
        {
            await rider.DoAsync<RiderTrip>($"{WorkPath}/change", new AnswerChange(trip.Id, quote.Id, false));
        }
        else
        {
            app.Clock.Move(TimeSpan.FromSeconds(121));
            (await SeeAsync(customer, trip.Id)).Change!.State.ShouldBe(ChangeState.Silent);
            (await rider.TryAsync($"{WorkPath}/change", new AnswerChange(trip.Id, quote.Id, true))).ShouldBe([TripErrorCodes.ChangeGone]);
        }

        var again = await customer.DoAsync<CustomerTrip>($"{TripPath}/another-rider", new TakeAnotherRider(trip.Id));

        (again.State, again.TotalPaisa, again.Stops[^1].Place, again.Change).ShouldBe((TripState.Searching, quote.Choices[0].TotalPaisa, _farGoal, null));
    }

    [Fact]
    public async Task A_waiting_rider_comes_to_a_new_pickup_far_away()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await AcceptedAsync(app);
        await rider.DoAsync<RiderTrip>($"{WorkPath}/arrive", new ArriveAtPickup(trip.Id, null));
        var quote = await AskAsync(customer, _otherPickup, Town.Goal);
        await ChangeAsync(customer, trip.Id, quote.Id);

        var changed = await rider.DoAsync<RiderTrip>($"{WorkPath}/change", new AnswerChange(trip.Id, quote.Id, true));

        (changed.State, changed.ArrivedAt, changed.Stops[0].Place).ShouldBe((TripState.Accepted, null, _otherPickup));
    }

    [Fact]
    public async Task After_the_start_the_pickup_stays()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await AcceptedAsync(app);
        var early = await AskAsync(customer, _otherPickup, Town.Goal);
        await ChangeAsync(customer, trip.Id, early.Id);
        await rider.DoAsync<RiderTrip>($"{WorkPath}/arrive", new ArriveAtPickup(trip.Id, null));
        await DriveOffAsync(customer, rider, trip.Id);

        (await rider.TryAsync($"{WorkPath}/change", new AnswerChange(trip.Id, early.Id, true))).ShouldBe([TripErrorCodes.ChangeGone]);
        var late = await AskAsync(customer, _otherPickup, Town.Goal);
        (await customer.TryAsync($"{TripPath}/change", new AskChange(trip.Id, late.Id, null))).ShouldBe([TripErrorCodes.PickupPassed]);
    }

    [Fact]
    public async Task While_a_rider_is_searched_the_change_counts_at_once_and_the_old_offer_is_gone()
    {
        await using var app = new RidesApp(containers);
        using var customer = await StartAsync(app);
        var (rider, _) = await AddRiderAsync(app, Near);
        var trip = await customer.BookAsync();
        await LookAsync(app);
        var old = (await rider.SeeAsync<OfferAnswer>(OfferPath)).Offer!;
        var quote = await AskAsync(customer, Town.Pickup, _farGoal);

        var changed = await customer.DoAsync<CustomerTrip>($"{TripPath}/change", new AskChange(trip.Id, quote.Id, ["Gate", "Market"]));

        (changed.TotalPaisa, changed.Change, changed.Stops[1].Name).ShouldBe((quote.Choices[0].TotalPaisa, null, "Market"));
        (await rider.TryAsync(OfferPath, new AnswerOffer(old.Id, true))).ShouldNotBeEmpty();
    }

    [Fact]
    public async Task Paid_waiting_stays_in_the_changed_price()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await AcceptedAsync(app);
        await rider.DoAsync<RiderTrip>($"{WorkPath}/arrive", new ArriveAtPickup(trip.Id, null));
        app.Clock.Move(TimeSpan.FromMinutes(7) + TimeSpan.FromSeconds(1));
        await DriveOffAsync(customer, rider, trip.Id);
        var quote = await AskAsync(customer, Town.Pickup, _farGoal);

        (await ChangeAsync(customer, trip.Id, quote.Id)).Change!.TotalPaisa.ShouldBe(quote.Choices[0].TotalPaisa + 400);
        var changed = await rider.DoAsync<RiderTrip>($"{WorkPath}/change", new AnswerChange(trip.Id, quote.Id, true));

        changed.TotalPaisa.ShouldBe(quote.Choices[0].TotalPaisa + 400);
        (await SeeAsync(customer, trip.Id)).Parts.Count(part => part.Kind == PricePartKind.Waiting).ShouldBe(1);
    }

    [Fact]
    public async Task Old_foreign_and_too_many_changes_are_refused()
    {
        await using var app = new RidesApp(containers);
        await Town.SetAsync(app, RideSettings.MostChanges, "1");
        var (customer, rider, trip) = await AcceptedAsync(app);
        using var stranger = app.SignInCustomer(out _);
        var foreign = await AskAsync(stranger, Town.Pickup, _farGoal);
        var old = await AskAsync(customer, Town.Pickup, _farGoal);
        (await customer.TryAsync($"{TripPath}/change", new AskChange(trip.Id, foreign.Id, null))).ShouldBe([TripErrorCodes.UnknownPrice]);
        (await stranger.TryAsync($"{TripPath}/change", new AskChange(trip.Id, foreign.Id, null))).ShouldBe([TripErrorCodes.Unknown]);
        (await rider.TryAsync($"{WorkPath}/change", new AnswerChange(trip.Id, old.Id, true))).ShouldBe([TripErrorCodes.ChangeGone]);
        app.Clock.Move(TimeSpan.FromMinutes(6));
        (await customer.TryAsync($"{TripPath}/change", new AskChange(trip.Id, old.Id, null))).ShouldBe([TripErrorCodes.OldPrice]);

        await ChangeAsync(customer, trip.Id, (await AskAsync(customer, Town.Pickup, _farGoal)).Id);
        var second = await AskAsync(customer, Town.Pickup, _nearGoal);
        (await customer.TryAsync($"{TripPath}/change", new AskChange(trip.Id, second.Id, null))).ShouldBe([TripErrorCodes.TooManyChanges]);
    }

    private static Task<QuoteView> AskAsync(HttpClient customer, params Place[] stops) =>
        customer.DoAsync<QuoteView>("/prices", new AskPrices(Guid.CreateVersion7(), stops));

    private static Task<CustomerTrip> ChangeAsync(HttpClient customer, Guid trip, Guid quote) =>
        customer.DoAsync<CustomerTrip>($"{TripPath}/change", new AskChange(trip, quote, null));
}
