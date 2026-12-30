using System.Net;
using Platform.Dangers;
using Platform.Rides.Contracts.Events;
using Platform.Testing;
using Platform.Tracking.Application.Meetings;
using Platform.Tracking.Contracts.Events;
using Platform.Tracking.Domain.Meetings;
using Platform.Tracking.Infrastructure.Meetings;
using Platform.Tracking.Tests.Running;

namespace Platform.Tracking.Tests.Meetings;

public sealed class PickupTests(Containers containers)
{
    private const string Send = "/trips/place";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Both_phones_show_the_same_number_until_the_rider_arrives()
    {
        await using var app = Open(out var heard);
        using var ride = await Pair.MeetAsync(app);

        var rider = await RideAsync(ride, 1440);
        var customer = await SeeAsync(ride.Customer, ride);

        rider.Meeting.ShouldBe(customer.Meeting);
        (rider.Meeting!.Metres, rider.Meeting.IsAbout, rider.Meeting.IsFresh, rider.Meeting.Step).ShouldBe((1400, false, true, MeetingStep.Coming));
        rider.Meeting.ArrivesAt!.Value.ShouldBe(app.Clock.GetUtcNow().AddSeconds(144), TimeSpan.FromSeconds(5));
        app.Clock.Move(TimeSpan.FromSeconds(60));
        (await RideAsync(ride, 354)).Meeting!.Metres.ShouldBe(350);
        app.Clock.Move(TimeSpan.FromSeconds(20));
        (await RideAsync(ride, 150)).Meeting!.Step.ShouldBe(MeetingStep.AlmostThere);
        app.Clock.Move(TimeSpan.FromSeconds(20));
        (await RideAsync(ride, 20)).Meeting!.Step.ShouldBe(MeetingStep.Arrived);

        heard.Of<RiderApproachChanged>().Select(news => (news.TripId, news.RiderId, news.State))
            .ShouldBe([(ride.TripId, ride.RiderId, RiderApproach.Coming), (ride.TripId, ride.RiderId, RiderApproach.AtPickup)]);
        app.Roads.Asked.ShouldBe(1);
        var arrival = heard.Of<ArrivalChanged>().ShouldHaveSingleItem();
        (arrival.TripId, arrival.CustomerId, arrival.RiderId, arrival.Goal).ShouldBe((ride.TripId, ride.CustomerId, ride.RiderId, ArrivalGoal.Pickup));
        arrival.ArrivesAt.ShouldBe(rider.Meeting.ArrivesAt.Value, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task A_late_rider_moves_the_time_of_arrival_once_for_each_minute()
    {
        await using var app = Open(out var heard);
        using var ride = await Pair.MeetAsync(app);

        for (var look = 0; look < 5; look++)
        {
            await RideAsync(ride, 1440);
            app.Clock.Move(TimeSpan.FromSeconds(30));
        }

        var told = heard.Of<ArrivalChanged>().Select(news => news.ArrivesAt).ToList();
        told.Count.ShouldBe(3);
        (told[1] - told[0]).ShouldBe(TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task An_old_number_is_said_with_its_age()
    {
        await using var app = Open(out _);
        using var ride = await Pair.MeetAsync(app);
        await RideAsync(ride, 500);
        var sent = app.Clock.GetUtcNow();
        app.Clock.Move(TimeSpan.FromSeconds(40));

        var seen = (await SeeAsync(ride.Customer, ride)).Meeting!;

        (seen.Metres, seen.IsFresh).ShouldBe((500, false));
        seen.At.ShouldBe(sent, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Another_road_is_planned_only_when_the_rider_left_the_first_one()
    {
        await using var app = Open(out _);
        using var ride = await Pair.MeetAsync(app);
        var first = (await RideAsync(ride, 1000)).Meeting!;
        app.Clock.Move(TimeSpan.FromSeconds(20));
        var beside = await ride.Rider.DoAsync<LiveTrip>(Send, ride.At(At(900, 60)));
        beside.Meeting!.RoadNumber.ShouldBe(first.RoadNumber);
        app.Clock.Move(TimeSpan.FromSeconds(20));
        (await ride.Rider.DoAsync<LiveTrip>(Send, ride.At(At(900, 200)))).Meeting!.RoadNumber.ShouldBe(first.RoadNumber);

        await ride.HearAsync<TripRouteChangedConsumer, TripRouteChanged>(
            new TripRouteChanged(ride.TripId, ride.CustomerId, ride.RiderId, app.Clock.GetUtcNow()));
        app.Clock.Move(TimeSpan.FromSeconds(5));
        var next = (await ride.Rider.DoAsync<LiveTrip>(Send, ride.At(At(900, 200)))).Meeting!;

        next.RoadNumber.ShouldNotBe(first.RoadNumber);
        var road = await ride.Customer.SeeAsync<TripRoadView>($"/trips/{ride.TripId}/road");
        (road.Number, road.Line[^1]).ShouldBe((next.RoadNumber, At(0)));
    }

    [Fact]
    public async Task A_customer_who_walks_away_becomes_a_second_place_and_the_road_leads_there()
    {
        await using var app = Open(out _);
        using var ride = await Pair.MeetAsync(app);
        (await RideAsync(ride, 2000)).Other.ShouldBeNull();
        (await WalkAsync(app, ride, 0, 60, 90)).NeedsNewPickup.ShouldBeFalse();
        (await SeeAsync(ride.Rider, ride)).Other.ShouldBeNull();
        await WalkAsync(app, ride, 120);
        (await SeeAsync(ride.Rider, ride)).Other!.Place.ShouldBe(At(120));

        await WaitToAskAsync(app, ride);
        (await RideAsync(ride, 1500)).Meeting!.LeadsToCustomer.ShouldBeTrue();
        (await RideAsync(ride, 1400, wantsPickup: true)).Other!.Place.ShouldBe(At(120));
    }

    [Fact]
    public async Task Very_far_away_the_customer_is_asked_for_a_new_pickup()
    {
        await using var app = Open(out _);
        using var ride = await Pair.MeetAsync(app);
        await RideAsync(ride, 2000);

        (await WalkAsync(app, ride, 0, 310, 320, 330)).NeedsNewPickup.ShouldBeTrue();
        await WaitToAskAsync(app, ride);
        var rider = await RideAsync(ride, 1900);

        rider.NeedsNewPickup.ShouldBeFalse();
        rider.Meeting!.LeadsToCustomer.ShouldBeFalse();
    }

    [Fact]
    public async Task Without_an_answer_from_Rides_the_places_still_work()
    {
        await using var app = Open(out var heard);
        app.Roads.Pickup = null;
        using var ride = await Pair.MeetAsync(app);

        (await RideAsync(ride, 1000)).Meeting.ShouldBeNull();
        (await SeeAsync(ride.Customer, ride)).Other!.Place.ShouldBe(At(1000));
        (await ride.Customer.GetAsync($"/trips/{ride.TripId}/road", Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await RideAsync(ride, 990);

        app.Roads.Asked.ShouldBe(1);
        heard.Of<RiderApproachChanged>().ShouldBeEmpty();
    }

    [Fact]
    public async Task Without_a_road_the_number_is_marked_as_about()
    {
        await using var app = Open(out _);
        app.Roads.HasRoad = false;
        using var ride = await Pair.MeetAsync(app);

        var seen = (await RideAsync(ride, 740)).Meeting!;

        (seen.Metres, seen.IsAbout, seen.ArrivesAt).ShouldBe((740, true, null));
    }

    [Fact]
    public async Task A_stranger_gets_no_road_and_the_start_ends_it()
    {
        await using var app = Open(out _);
        using var ride = await Pair.MeetAsync(app);
        await RideAsync(ride, 700);
        using var stranger = app.SignIn();
        (await stranger.GetAsync($"/trips/{ride.TripId}/road", Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await ride.StartAsync(1);

        (await SeeAsync(ride.Customer, ride)).Meeting.ShouldBeNull();
        (await ride.Rider.GetAsync($"/trips/{ride.TripId}/road", Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static Place At(double metres, double aside = 0) => Place.Create(
        23 + (metres / Place.MetresPerDegree), 90 + (aside / Place.MetresPerDegree / Math.Cos(double.DegreesToRadians(23))));

    private static async Task<LiveTrip> WalkAsync(TrackingApp app, Pair ride, params double[] metres)
    {
        LiveTrip? seen = null;

        foreach (var one in metres)
        {
            app.Clock.Move(TimeSpan.FromSeconds(30));
            seen = await ride.Customer.DoAsync<LiveTrip>(Send, ride.At(At(one), true));
        }

        return seen!;
    }

    private static Task<LiveTrip> RideAsync(Pair ride, double metres, bool wantsPickup = false) =>
        ride.Rider.DoAsync<LiveTrip>(Send, ride.At(At(metres)) with { WantsPickup = wantsPickup });

    private static Task<LiveTrip> SeeAsync(HttpClient client, Pair ride) => client.SeeAsync<LiveTrip>($"/trips/{ride.TripId}/live");

    private static async Task WaitToAskAsync(TrackingApp app, Pair ride)
    {
        await app.LetAskAgainAsync(ride.TripId);
        app.Clock.Move(TimeSpan.FromSeconds(10));
    }

    private TrackingApp Open(out HeardEvents heard)
    {
        heard = new HeardEvents();
        var app = new TrackingApp(containers) { Heard = heard };
        app.Roads.Pickup = At(0);
        return app;
    }
}
