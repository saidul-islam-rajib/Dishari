using Microsoft.Extensions.DependencyInjection;
using Platform.Rides.Application;
using Platform.Rides.Application.Cancelling;
using Platform.Rides.Application.Offers;
using Platform.Rides.Application.Trips;
using Platform.Rides.Application.Work;
using Platform.Rides.Domain.Cancelling;
using Platform.Rides.Domain.Trips;
using Platform.Rides.Infrastructure.Trips;
using Platform.Rides.Tests.Running;
using Platform.Testing;
using Platform.Tracking.Contracts.Events;
using static Platform.Rides.Tests.Running.Rides;

namespace Platform.Rides.Tests.Cancelling;

public sealed class CancellingTests(Containers containers)
{
    private const string Path = $"{TripPath}/cancel";
    private const long Fine = 2000;

    [Theory]
    [InlineData(179, FineCause.FreeTime, 0)]
    [InlineData(181, FineCause.OwnChoice, Fine)]
    public async Task A_customer_pays_only_after_the_free_time(int seconds, FineCause cause, long paisa)
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await AcceptedAsync(app);
        app.Clock.Move(TimeSpan.FromSeconds(seconds));

        var shown = await AskAsync(customer, trip.Id, CancelReason.ChangedMind);
        await SendAsync(customer, trip.Id, shown.Number);

        (shown.Cause, shown.FinePaisa, shown.IsFinedSelf, shown.IsFinedOther).ShouldBe((cause, paisa, paisa > 0, false));
        (await SeeAsync(customer, trip.Id)).State.ShouldBe(TripState.Cancelled);
        (await rider.SeeAsync<RiderTripAnswer>(WorkPath)).Trip.ShouldBeNull();
    }

    [Theory]
    [InlineData(179, FineCause.FreeTime, 0)]
    [InlineData(181, FineCause.OwnChoice, Fine)]
    public async Task When_the_rider_cancels_the_customer_keeps_the_price_and_gets_another_rider(int seconds, FineCause cause, long paisa)
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await AcceptedAsync(app);
        app.Clock.Move(TimeSpan.FromSeconds(seconds));

        var shown = await AskAsync(rider, trip.Id, CancelReason.ChangedMind);
        await SendAsync(rider, trip.Id, shown.Number);
        await SendAsync(rider, trip.Id, shown.Number);

        (shown.Cause, shown.FinePaisa, shown.IsFinedSelf).ShouldBe((cause, paisa, paisa > 0));
        var searching = await SeeAsync(customer, trip.Id);
        (searching.State, searching.TotalPaisa, searching.FreeUntil).ShouldBe((TripState.Searching, trip.TotalPaisa, null));
        await LookAsync(app);
        (await rider.SeeAsync<OfferAnswer>(OfferPath)).Offer.ShouldBeNull();
        var (second, _) = await AddRiderAsync(app, Farther);
        await AcceptAsync(app, second);
        (await SeeAsync(customer, trip.Id)).State.ShouldBe(TripState.Accepted);
        (await rider.TryAsync($"{Path}/ask", new AskCancel(trip.Id, CancelReason.ChangedMind))).ShouldBe([TripErrorCodes.Unknown]);
    }

    [Fact]
    public async Task A_new_free_time_counts_from_the_next_accept()
    {
        await using var app = new RidesApp(containers);
        var (customer, _, trip) = await AcceptedAsync(app);
        await Town.SetAsync(app, RideSettings.FreeCancelMinutes, "0");
        app.Clock.Move(TimeSpan.FromMinutes(2));

        (await AskAsync(customer, trip.Id, CancelReason.ChangedMind)).Cause.ShouldBe(FineCause.FreeTime);
    }

    [Fact]
    public async Task What_was_shown_is_what_counts()
    {
        await using var app = new RidesApp(containers);
        var (customer, _, trip) = await AcceptedAsync(app);
        app.Clock.Move(TimeSpan.FromSeconds(170));
        var shown = await AskAsync(customer, trip.Id, CancelReason.ChangedMind);
        await Town.SetAsync(app, RideSettings.FinePaisa, "3000");
        app.Clock.Move(TimeSpan.FromSeconds(60));

        await SendAsync(customer, trip.Id, shown.Number);
        await SendAsync(customer, trip.Id, shown.Number);

        (await ListCancelsAsync(app, trip.Id)).ShouldHaveSingleItem().FinePaisa.ShouldBe(0);
    }

    [Fact]
    public async Task An_old_foreign_or_replaced_answer_cancels_nothing()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await AcceptedAsync(app);
        using var stranger = app.SignInCustomer(out _);
        var first = await AskAsync(customer, trip.Id, CancelReason.ChangedMind);
        var second = await AskAsync(customer, trip.Id, CancelReason.WrongPlace);

        (await customer.TryAsync(Path, new CancelTrip(trip.Id, first.Number))).ShouldBe([CancelErrorCodes.AskAgain]);
        (await rider.TryAsync(Path, new CancelTrip(trip.Id, second.Number))).ShouldBe([CancelErrorCodes.AskAgain]);
        (await stranger.TryAsync(Path, new CancelTrip(trip.Id, second.Number))).ShouldBe([TripErrorCodes.Unknown]);
        (await stranger.TryAsync($"{Path}/ask", new AskCancel(trip.Id, CancelReason.ChangedMind))).ShouldBe([TripErrorCodes.Unknown]);
        app.Clock.Move(TimeSpan.FromSeconds(121));
        (await customer.TryAsync(Path, new CancelTrip(trip.Id, second.Number))).ShouldBe([CancelErrorCodes.AskAgain]);
        (await SeeAsync(customer, trip.Id)).State.ShouldBe(TripState.Accepted);
    }

    [Fact]
    public async Task Both_at_once_gives_one_cancel()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await AcceptedAsync(app);
        app.Clock.Move(TimeSpan.FromMinutes(4));
        var one = await AskAsync(customer, trip.Id, CancelReason.ChangedMind);
        var other = await AskAsync(rider, trip.Id, CancelReason.ChangedMind);

        var results = await Task.WhenAll(
            customer.TryAsync(Path, new CancelTrip(trip.Id, one.Number)),
            rider.TryAsync(Path, new CancelTrip(trip.Id, other.Number)));

        results.Count(codes => codes.Length == 0).ShouldBe(1);
        (await ListCancelsAsync(app, trip.Id)).Count.ShouldBe(1);
    }

    [Fact]
    public async Task Cancel_and_start_at_once_let_only_one_win()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await AcceptedAsync(app);
        await rider.DoAsync<RiderTrip>($"{WorkPath}/arrive", new ArriveAtPickup(trip.Id, null));
        var code = await CodeAsync(customer, trip.Id);
        var shown = await AskAsync(customer, trip.Id, CancelReason.ChangedMind);

        var results = await Task.WhenAll(
            customer.TryAsync(Path, new CancelTrip(trip.Id, shown.Number)),
            rider.TryAsync($"{WorkPath}/start", new StartTrip(trip.Id, code, null)));

        results.Count(codes => codes.Length == 0).ShouldBe(1);
        (await SeeAsync(customer, trip.Id)).State.ShouldBe(results[0].Length == 0 ? TripState.Cancelled : TripState.Riding);
    }

    [Fact]
    public async Task After_the_start_a_ride_ends_early_instead()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await RidingAsync(app);

        (await customer.TryAsync($"{Path}/ask", new AskCancel(trip.Id, CancelReason.ChangedMind))).ShouldBe([TripErrorCodes.StateChanged]);
        (await rider.TryAsync($"{Path}/ask", new AskCancel(trip.Id, CancelReason.Accident))).ShouldBe([TripErrorCodes.StateChanged]);
    }

    [Theory]
    [InlineData(RiderApproach.Standing)]
    [InlineData(RiderApproach.WrongWay)]
    public async Task A_rider_who_does_not_come_gets_the_fine(RiderApproach state)
    {
        await using var app = new RidesApp(containers);
        var (customer, riderAccount, trip) = await AcceptedWithAccountAsync(app);
        app.Clock.Move(TimeSpan.FromMinutes(1));
        await HearAsync(app, trip.Id, riderAccount, state);
        app.Clock.Move(TimeSpan.FromSeconds(179));
        (await AskAsync(customer, trip.Id, CancelReason.RiderNotComing)).Cause.ShouldBe(FineCause.OwnChoice);
        app.Clock.Move(TimeSpan.FromSeconds(1));

        var shown = await AskAsync(customer, trip.Id, CancelReason.ChangedMind);
        await SendAsync(customer, trip.Id, shown.Number);

        (shown.Cause, shown.IsFinedSelf, shown.IsFinedOther, shown.FinePaisa).ShouldBe((FineCause.OtherPerson, false, true, Fine));
        var cancel = (await ListCancelsAsync(app, trip.Id)).ShouldHaveSingleItem();
        (cancel.Verdict.Fined, cancel.RiderId, cancel.HadTravelled).ShouldBe((TripPerson.Rider, riderAccount, false));
    }

    [Fact]
    public async Task News_from_another_rider_or_from_before_changes_nothing()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await AcceptedWithAccountAsync(app);
        await HearAsync(app, trip.Id, Guid.CreateVersion7(), RiderApproach.Standing);
        await HearAsync(app, Guid.CreateVersion7(), rider, RiderApproach.Standing);
        await HearAsync(app, trip.Id, rider, RiderApproach.Standing, TimeSpan.FromMinutes(-1));
        (await SeeAsync(customer, trip.Id)).Approach.ShouldBeNull();

        app.Clock.Move(TimeSpan.FromMinutes(1));
        await HearAsync(app, trip.Id, rider, RiderApproach.Coming);
        await HearAsync(app, trip.Id, rider, RiderApproach.WrongWay, TimeSpan.FromSeconds(-10));

        (await SeeAsync(customer, trip.Id)).Approach.ShouldBe(ApproachState.Coming);
    }

    [Fact]
    public async Task A_late_rider_who_keeps_coming_costs_nobody_anything()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await AcceptedWithAccountAsync(app);
        var expected = (await SeeAsync(customer, trip.Id)).ExpectedAt!.Value;
        app.Clock.Move(TimeSpan.FromSeconds(1));
        await HearAsync(app, trip.Id, rider, RiderApproach.Coming);
        app.Clock.Move(expected - app.Clock.GetUtcNow() + TimeSpan.FromMinutes(10) - TimeSpan.FromSeconds(1));
        (await AskAsync(customer, trip.Id, CancelReason.TakesTooLong)).Cause.ShouldBe(FineCause.OwnChoice);
        app.Clock.Move(TimeSpan.FromSeconds(2));

        var shown = await AskAsync(customer, trip.Id, CancelReason.TakesTooLong);

        (shown.Cause, shown.FinePaisa, shown.IsFinedOther).ShouldBe((FineCause.Late, 0, false));
    }

    [Theory]
    [InlineData(CancelReason.Unsafe, FineCause.Safety)]
    [InlineData(CancelReason.Accident, FineCause.Safety)]
    [InlineData(CancelReason.Emergency, FineCause.Safety)]
    [InlineData(CancelReason.AskedToCancel, FineCause.Claim)]
    [InlineData(CancelReason.OtherVehicleOrPerson, FineCause.Claim)]
    [InlineData(CancelReason.RiderNotComing, FineCause.Claim)]
    public async Task A_customer_with_a_good_reason_pays_nothing_and_the_team_looks(CancelReason reason, FineCause cause)
    {
        await using var app = new RidesApp(containers);
        var (customer, _, trip) = await AcceptedAsync(app);
        app.Clock.Move(TimeSpan.FromMinutes(5));

        var shown = await AskAsync(customer, trip.Id, reason);
        await SendAsync(customer, trip.Id, shown.Number);

        (shown.Cause, shown.FinePaisa).ShouldBe((cause, 0));
        (await ListCancelsAsync(app, trip.Id)).ShouldHaveSingleItem().Verdict.ShouldBe(new Verdict(cause, null, true));
    }

    [Theory]
    [InlineData(CancelReason.Breakdown, FineCause.Claim)]
    [InlineData(CancelReason.RoadClosed, FineCause.Claim)]
    [InlineData(CancelReason.AskedToCancel, FineCause.Claim)]
    [InlineData(CancelReason.Accident, FineCause.Safety)]
    public async Task A_rider_with_a_good_reason_pays_nothing(CancelReason reason, FineCause cause)
    {
        await using var app = new RidesApp(containers);
        var (_, rider, trip) = await AcceptedAsync(app);
        app.Clock.Move(TimeSpan.FromMinutes(5));

        var shown = await AskAsync(rider, trip.Id, reason);

        (shown.Cause, shown.FinePaisa).ShouldBe((cause, 0));
    }

    [Fact]
    public async Task A_reason_must_suit_the_person()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await AcceptedAsync(app);

        (await customer.TryAsync($"{Path}/ask", new AskCancel(trip.Id, CancelReason.Breakdown))).ShouldBe([CancelErrorCodes.WrongReason]);
        (await customer.TryAsync($"{Path}/ask", new AskCancel(trip.Id, CancelReason.CustomerMissing))).ShouldBe([CancelErrorCodes.WrongReason]);
        (await rider.TryAsync($"{Path}/ask", new AskCancel(trip.Id, CancelReason.TakesTooLong))).ShouldBe([CancelErrorCodes.WrongReason]);
    }

    [Fact]
    public async Task After_the_third_rider_the_customer_leaves_for_free()
    {
        await using var app = new RidesApp(containers);
        await Town.SetAsync(app, RideSettings.MostRiders, "1");
        var (customer, _, trip) = await AcceptedAsync(app);
        app.Clock.Move(TimeSpan.FromMinutes(5));

        (await AskAsync(customer, trip.Id, CancelReason.ChangedMind)).Cause.ShouldBe(FineCause.TooManyRiders);
    }

    [Fact]
    public async Task A_customer_who_does_not_come_gets_the_fine_only_when_the_rider_stands_at_the_pickup()
    {
        await using var app = new RidesApp(containers);
        var (customer, account, trip) = await AcceptedWithAccountAsync(app);
        using var rider = customer.Rider;
        (await rider.TryAsync($"{Path}/ask", new AskCancel(trip.Id, CancelReason.CustomerMissing))).ShouldBe([CancelErrorCodes.NotMissing]);
        app.Clock.Move(TimeSpan.FromSeconds(1));
        await rider.DoAsync<RiderTrip>($"{WorkPath}/arrive", new ArriveAtPickup(trip.Id, null));
        app.Clock.Move(TimeSpan.FromSeconds(599));
        await HearAsync(app, trip.Id, account, RiderApproach.WrongWay, TimeSpan.FromSeconds(-300));
        app.Clock.Move(TimeSpan.FromSeconds(1));
        (await rider.TryAsync($"{Path}/ask", new AskCancel(trip.Id, CancelReason.CustomerMissing))).ShouldBe([CancelErrorCodes.NotMissing]);
        await HearAsync(app, trip.Id, account, RiderApproach.AtPickup);

        var shown = await AskAsync(rider, trip.Id, CancelReason.CustomerMissing);
        await SendAsync(rider, trip.Id, shown.Number);

        (shown.Cause, shown.IsFinedOther, shown.FinePaisa).ShouldBe((FineCause.OtherPerson, true, Fine));
        (await SeeAsync(customer.Client, trip.Id)).State.ShouldBe(TripState.Cancelled);
        var cancel = (await ListCancelsAsync(app, trip.Id)).ShouldHaveSingleItem();
        (cancel.Verdict.Fined, cancel.HadTravelled).ShouldBe((TripPerson.Customer, true));
    }

    private sealed record Pair(HttpClient Client, HttpClient Rider)
    {
        public static implicit operator HttpClient(Pair pair) => pair.Client;
    }

    private static async Task<(Pair Customer, Guid Rider, CustomerTrip Trip)> AcceptedWithAccountAsync(RidesApp app)
    {
        var customer = await StartAsync(app);
        var (rider, account) = await AddRiderAsync(app, Near);
        var trip = await customer.BookAsync();
        await AcceptAsync(app, rider);
        return (new Pair(customer, rider), account, trip);
    }

    private static Task<ShownCancel> AskAsync(HttpClient person, Guid trip, CancelReason reason) =>
        person.DoAsync<ShownCancel>($"{Path}/ask", new AskCancel(trip, reason));

    private static async Task SendAsync(HttpClient person, Guid trip, Guid number) =>
        (await person.TryAsync(Path, new CancelTrip(trip, number))).ShouldBeEmpty();

    private static Task HearAsync(RidesApp app, Guid trip, Guid rider, RiderApproach state, TimeSpan shift = default) =>
        app.HearAsync<ApproachConsumer, RiderApproachChanged>(new RiderApproachChanged(trip, rider, state, app.Clock.GetUtcNow() + shift));

    private static Task<IReadOnlyList<TripCancel>> ListCancelsAsync(RidesApp app, Guid trip) => app.UseAsync(async services =>
        (await services.GetRequiredService<ITripStore>().FindAsync(new TripId(trip), TestContext.Current.CancellationToken))!.Cancels);
}
