using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Rides.Application;
using Platform.Rides.Application.Access;
using Platform.Rides.Application.Fines;
using Platform.Rides.Application.Offers;
using Platform.Rides.Application.Ratings;
using Platform.Rides.Application.Trips;
using Platform.Rides.Application.Work;
using Platform.Rides.Domain.Fines;
using Platform.Rides.Domain.Ratings;
using Platform.Rides.Domain.Trips;
using Platform.Rides.Infrastructure.OwnParts;
using Platform.Rides.Tests.Running;
using Platform.Testing;
using static Platform.Rides.Tests.Running.Rides;

namespace Platform.Rides.Tests.Ratings;

public sealed class RatingTests(Containers containers)
{
    private const string Rate = "/trips/rate";
    private const string Team = "/admin/ratings";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Both_rate_once_and_each_sees_an_average_without_a_name()
    {
        await using var app = await OpenAsync(2);
        var ride = await FinishedAsync(app);
        var form = await ReadAsync(ride.Customer, ride.Trip);
        (form.About, form.Stars, form.IsOpen, form.LowStars).ShouldBe((TripPerson.Rider, null, true, 3));
        form.Offered.ShouldContain(choice => choice.Key == "careful_rider" && choice.IsPraise);
        form.Offered.ShouldNotContain(choice => choice.About == RatedPerson.Customer);

        var given = await RateAsync(ride.Customer, ride.Trip, 5, "careful_rider", "careful_rider", "friendly");
        (given.Stars, given.IsOpen).ShouldBe((5, false));
        given.Choices.ShouldBe(["careful_rider", "friendly"], true);
        (await RateAsync(ride.Customer, ride.Trip, 5, "friendly", "careful_rider")).Stars.ShouldBe(5);
        (await TryRateAsync(ride.Customer, ride.Trip, 1, "rude")).ShouldBe([RatingErrorCodes.Given]);
        (await RateAsync(ride.Rider, ride.Trip, 4)).About.ShouldBe(TripPerson.Customer);
        await RateAsync(ride.Customer, await AgainAsync(app, ride), 4, "careful_rider");

        (await AboutRiderAsync(ride)).Average.ShouldBeNull();
        app.Clock.Move(TimeSpan.FromDays(8));

        var record = await AboutRiderAsync(ride);
        (record.Person, record.Average, record.Trips).ShouldBe((TripPerson.Rider, 4.5, 2));
        record.Metres!.Value.ShouldBeGreaterThan(0);
        record.Praise.ShouldBe([new PraiseCount("careful_rider", 2), new PraiseCount("friendly", 1)]);
        var own = await ride.Rider.SeeAsync<OwnRecords>("/records");
        (own.AsRider!.Average, own.AsCustomer.Trips, own.AsCustomer.Average).ShouldBe((4.5, 0, null));
        (await ride.Customer.SeeAsync<OwnRecords>("/records")).AsRider.ShouldBeNull();
        (await ride.Customer.SeeAsync<PersonRecord>($"/records/riders/{ride.RiderId}")).Average.ShouldBe(4.5);
        (await ride.Rider.SeeAsync<PersonRecord>($"/trips/{ride.Trip}/person")).ShouldSatisfyAllConditions(
            customer => customer.Person.ShouldBe(TripPerson.Customer),
            customer => customer.Trips.ShouldBe(2),
            customer => customer.Metres.ShouldBeNull());
        (await ride.Rider.TrySeeAsync($"/records/riders/{ride.CustomerId}")).ShouldBe([TripErrorCodes.Unknown]);
    }

    [Fact]
    public async Task A_rider_sees_the_customers_record_before_the_answer()
    {
        await using var app = await OpenAsync(2);
        var ride = await FinishedAsync(app);
        await ride.Customer.BookAsync();
        await LookAsync(app);

        var customer = (await ride.Rider.SeeAsync<OfferAnswer>(OfferPath)).Offer!.Customer;

        (customer.Person, customer.Average, customer.Trips).ShouldBe((TripPerson.Customer, null, 1));
    }

    [Fact]
    public async Task A_low_rating_needs_a_fitting_reason_and_traffic_never_counts()
    {
        await using var app = await OpenAsync(2);
        var ride = await FinishedAsync(app);

        (await TryRateAsync(ride.Customer, ride.Trip, 0)).ShouldNotBeEmpty();
        (await TryRateAsync(ride.Customer, ride.Trip, 6)).ShouldNotBeEmpty();
        (await TryRateAsync(ride.Customer, ride.Trip, 2)).ShouldBe([RatingErrorCodes.ReasonNeeded]);
        (await TryRateAsync(ride.Customer, ride.Trip, 2, "friendly")).ShouldBe([RatingErrorCodes.ReasonNeeded]);
        (await TryRateAsync(ride.Customer, ride.Trip, 2, "paid_less")).ShouldBe([RatingErrorCodes.WrongChoice]);
        (await TryRateAsync(ride.Customer, ride.Trip, 2, "invented")).ShouldBe([RatingErrorCodes.WrongChoice]);
        await RateAsync(ride.Customer, ride.Trip, 1, "traffic", "weather");
        await RateAsync(ride.Customer, await AgainAsync(app, ride), 5);
        await RateAsync(ride.Customer, await AgainAsync(app, ride), 5);
        app.Clock.Move(TimeSpan.FromDays(8));

        (await AboutRiderAsync(ride)).Average.ShouldBe(5);
        (await ListAsync(app)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Nobody_rates_a_running_an_old_or_a_strangers_ride()
    {
        await using var app = await OpenAsync(2);
        var (customer, rider, trip) = await RidingAsync(app);
        (await TryRateAsync(customer, trip.Id, 5)).ShouldBe([TripErrorCodes.Unknown]);
        await rider.DoAsync<RiderTrip>($"{WorkPath}/finish", new FinishTrip(trip.Id, Town.Goal, null));
        var stranger = app.SignInCustomer(out _);

        (await TryRateAsync(stranger, trip.Id, 5)).ShouldBe([TripErrorCodes.Unknown]);
        (await stranger.TrySeeAsync($"/trips/{trip.Id}/rating")).ShouldBe([TripErrorCodes.Unknown]);
        (await stranger.TrySeeAsync($"/trips/{trip.Id}/person")).ShouldBe([TripErrorCodes.Unknown]);
        app.Clock.Move(TimeSpan.FromDays(7));

        (await TryRateAsync(customer, trip.Id, 5)).ShouldBe([RatingErrorCodes.TooLate]);
        (await ReadAsync(customer, trip.Id)).IsOpen.ShouldBeFalse();
    }

    [Fact]
    public async Task An_angry_answer_waits_for_the_team_and_blocks_nobody()
    {
        await using var app = await OpenAsync(2);
        var ride = await FinishedAsync(app);
        await RateAsync(ride.Rider, ride.Trip, 1, "rude");
        await RateAsync(ride.Customer, ride.Trip, 1, "rude");

        var waiting = (await ListAsync(app)).ShouldHaveSingleItem();
        (waiting.State, waiting.AboutId, waiting.ById).ShouldBe((RatingState.Waiting, ride.RiderId, ride.CustomerId));
        var next = await AgainAsync(app, ride);
        await RateAsync(ride.Customer, next, 5);
        await RateAsync(ride.Customer, await AgainAsync(app, ride), 5);
        app.Clock.Move(TimeSpan.FromDays(8));
        (await AboutRiderAsync(ride)).Average.ShouldBe(5);

        using var team = app.SignIn(Permissions.CheckRatings);
        (await team.TryAsync($"{Team}/decide", new DecideRating(waiting.Id, true, " ", waiting.Version))).ShouldNotBeEmpty();
        (await team.TryAsync($"{Team}/decide", new DecideRating(Guid.NewGuid(), true, "Looked", 1))).ShouldBe([RatingErrorCodes.Unknown]);
        (await team.DoAsync<TeamRating>($"{Team}/decide", new DecideRating(waiting.Id, true, "Looked at the ride", waiting.Version)))
            .State.ShouldBe(RatingState.Counted);
        (await team.TryAsync($"{Team}/decide", new DecideRating(waiting.Id, false, "Twice", waiting.Version)))
            .ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
        (await AboutRiderAsync(ride)).Average.ShouldBe(3.7);
        (await ListAsync(app)).ShouldBeEmpty();
        var low = (await team.SeeAsync<IReadOnlyList<TeamRating>>($"{Team}?accountId={ride.RiderId}")).ShouldHaveSingleItem();
        await team.DoAsync<TeamRating>($"{Team}/decide", new DecideRating(low.Id, false, "Unfair", low.Version));
        (await AboutRiderAsync(ride)).Average.ShouldBe(5);
    }

    [Fact]
    public async Task Safety_and_a_falling_average_go_to_the_team()
    {
        await using var app = await OpenAsync(2);
        var ride = await FinishedAsync(app);
        await RateAsync(ride.Customer, ride.Trip, 3, "late_to_pickup");
        (await ListAsync(app)).ShouldBeEmpty();

        await RateAsync(ride.Customer, await AgainAsync(app, ride), 3, "late_to_pickup");
        (await ListAsync(app)).ShouldHaveSingleItem().Stars.ShouldBe(3);
        await RateAsync(ride.Rider, await AgainAsync(app, ride), 3, "felt_unsafe");

        (await ListAsync(app)).Select(rating => rating.About).ShouldBe([TripPerson.Rider, TripPerson.Customer]);
    }

    [Fact]
    public async Task Members_never_decide_about_their_own_rides_and_others_need_the_right()
    {
        await using var app = await OpenAsync(2);
        using var opener = app.SignInTeam();
        await Town.OpenAsync(app, opener);
        var customer = app.SignInCustomer(out var customerId);
        using var member = app.SignInWithAccount(out var account, Permissions.CheckRatings, Permissions.DecideFines);
        await app.LearnRiderAsync(account);
        await member.DoAsync<OwnWork>("/work/online", new GoOnline());
        var trip = await AgainAsync(app, new Ride(customer, customerId, member, account, Guid.Empty));
        await RateAsync(customer, trip, 1, "careless_riding");
        var rating = (await ListAsync(app)).ShouldHaveSingleItem();

        (await member.TryAsync($"{Team}/decide", new DecideRating(rating.Id, false, "Mine", rating.Version))).ShouldBe([RatingErrorCodes.OwnCase]);
        (await member.TryAsync("/admin/ride-pauses/lift", new LiftPause(account, "Mine"))).ShouldBe([FineErrorCodes.OwnCase]);
        (await customer.TrySeeAsync(Team)).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await customer.TryAsync($"{Team}/decide", new DecideRating(rating.Id, false, "Mine", rating.Version))).ShouldBe([RequestErrorCodes.NotAllowed]);
    }

    [Fact]
    public async Task A_deleted_account_takes_its_ratings_along_but_not_what_it_gave()
    {
        await using var app = await OpenAsync(2);
        var ride = await FinishedAsync(app);
        await RateAsync(ride.Customer, ride.Trip, 1, "careless_riding");
        await RateAsync(ride.Rider, ride.Trip, 5);
        var parts = await app.UseAsync(services => services.GetRequiredService<IOwnParts>().ReadAsync(ride.CustomerId, Token));
        parts.ShouldContainKey("ratingsGiven");
        parts.ShouldContainKey("ratingsReceived");

        await app.HearAsync<LeavingConsumer, AccountDeleted>(new AccountDeleted(ride.CustomerId, app.Clock.GetUtcNow()));

        var left = await app.UseAsync(services => services.GetRequiredService<IRatingStore>().ListOfTripAsync(ride.Trip, Token));
        (left.ShouldHaveSingleItem().ById, left[0].AboutId).ShouldBe((null, ride.RiderId));
        (await TryRateAsync(ride.Rider, ride.Trip, 5)).ShouldBe([TripErrorCodes.Unknown]);
    }

    [Fact]
    public async Task Two_taps_at_once_leave_one_rating()
    {
        await using var app = await OpenAsync(2);
        var ride = await FinishedAsync(app);

        var answers = await Task.WhenAll(Enumerable.Range(1, 4).Select(_ => TryRateAsync(ride.Customer, ride.Trip, 5)));

        answers.ShouldAllBe(codes => codes.Length == 0);
        (await app.UseAsync(services => services.GetRequiredService<IRatingStore>().ListOfTripAsync(ride.Trip, Token))).ShouldHaveSingleItem();
    }

    private async Task<RidesApp> OpenAsync(int fewest)
    {
        var app = new RidesApp(containers) { Heard = new HeardEvents() };
        await Town.SetAsync(app, RideSettings.FewestRatings, $"{fewest}");
        return app;
    }

    private static async Task<Ride> FinishedAsync(RidesApp app)
    {
        using var team = app.SignInTeam();
        await Town.OpenAsync(app, team);
        var customer = app.SignInCustomer(out var customerId);
        var (rider, riderId) = await AddRiderAsync(app, Near);
        var ride = new Ride(customer, customerId, rider, riderId, Guid.Empty);
        return ride with { Trip = await AgainAsync(app, ride) };
    }

    private static async Task<Guid> AgainAsync(RidesApp app, Ride ride)
    {
        app.Nearby.Put(ride.RiderId, Near);
        var trip = await ride.Customer.BookAsync();
        await AcceptAsync(app, ride.Rider);
        await ride.Rider.DoAsync<RiderTrip>($"{WorkPath}/arrive", new ArriveAtPickup(trip.Id, null));
        await DriveOffAsync(ride.Customer, ride.Rider, trip.Id);
        await ride.Rider.DoAsync<RiderTrip>($"{WorkPath}/finish", new FinishTrip(trip.Id, Town.Goal, null));
        return trip.Id;
    }

    private static Task<TripRating> ReadAsync(HttpClient person, Guid trip) => person.SeeAsync<TripRating>($"/trips/{trip}/rating");

    private static Task<PersonRecord> AboutRiderAsync(Ride ride) => ride.Customer.SeeAsync<PersonRecord>($"/trips/{ride.Trip}/person");

    private static Task<TripRating> RateAsync(HttpClient person, Guid trip, int stars, params string[] choices) =>
        person.DoAsync<TripRating>(Rate, new RateTrip(trip, stars, choices));

    private static Task<string[]> TryRateAsync(HttpClient person, Guid trip, int stars, params string[] choices) =>
        person.TryAsync(Rate, new RateTrip(trip, stars, choices));

    private static async Task<IReadOnlyList<TeamRating>> ListAsync(RidesApp app)
    {
        using var team = app.SignIn(Permissions.CheckRatings);
        return await team.SeeAsync<IReadOnlyList<TeamRating>>(Team);
    }

    private sealed record Ride(HttpClient Customer, Guid CustomerId, HttpClient Rider, Guid RiderId, Guid Trip);
}
