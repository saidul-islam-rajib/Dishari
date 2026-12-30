using Platform.Application;
using Platform.Dangers;
using Platform.Rides.Contracts.Events;
using Platform.Testing;
using Platform.Tracking.Application.Meetings;
using Platform.Tracking.Contracts.Events;
using Platform.Tracking.Domain.Meetings;
using Platform.Tracking.Infrastructure.Meetings;
using Platform.Tracking.Tests.Running;

namespace Platform.Tracking.Tests.Meetings;

public sealed class RideWatchTests(Containers containers)
{
    private const double Accuracy = 5;
    private const double MetresInDegree = 111_195;
    private static readonly Place _start = new(23, 90);
    private static readonly Place _stop = new(23.05, 90);
    private static readonly Place _goal = new(23.1, 90);
    private static readonly DateTimeOffset _at = new(2027, 1, 1, 6, 0, 0, TimeSpan.Zero);
    private static readonly RoadPlan _plan = new(Guid.Empty, _start, _goal, false, [_start, _goal], 11_000, 1500) { Stops = [_start, _stop, _goal] };
    private static readonly WatchRule _rule = new(
        60, TimeSpan.FromMinutes(10), 150, 400, TimeSpan.FromMinutes(3), TimeSpan.FromSeconds(60), TimeSpan.FromMinutes(20));

    [Fact]
    public void A_long_stop_is_noticed_once_and_again_only_much_later()
    {
        var watch = Stand(null, new Place(23.02, 90), 0, 9);
        watch.Doubt.ShouldBeNull();
        watch = Stand(watch, new Place(23.0202, 90), 10, 10);
        (watch.Doubt, watch.ShouldTell(_rule)).ShouldBe((RideDoubt.LongStop, true));

        watch = Stand(watch.Told(), new Place(23.02, 90), 11, 29);
        watch.ShouldTell(_rule).ShouldBeFalse();
        Stand(watch, new Place(23.02, 90), 30, 30).ShouldTell(_rule).ShouldBeTrue();
    }

    [Theory]
    [InlineData(23)]
    [InlineData(23.0505)]
    [InlineData(23.0995)]
    public void Standing_at_a_stop_of_the_ride_is_normal(double latitude) =>
        Stand(null, new Place(latitude, 90), 0, 40).Doubt.ShouldBeNull();

    [Fact]
    public void Slow_traffic_is_no_stop()
    {
        RideWatch? watch = null;

        for (var minute = 0; minute < 30; minute++)
        {
            watch = Stand(watch, new Place(23.01 + (minute * 0.0006), 90), minute, minute);
            watch.Doubt.ShouldBeNull();
        }
    }

    [Fact]
    public void The_time_in_a_tunnel_does_not_count()
    {
        var watch = Stand(null, new Place(23.02, 90), 0, 1);
        watch = Stand(watch, new Place(23.02, 90), 12, 12);

        watch.Doubt.ShouldBeNull();
        Stand(watch, new Place(23.02, 90), 13, 22).Doubt.ShouldBe(RideDoubt.LongStop);
    }

    [Theory]
    [InlineData(-0.0003, true)]
    [InlineData(0.0003, false)]
    public void Another_road_matters_only_when_it_does_not_lead_closer(double step, bool isNoticed)
    {
        RideWatch? watch = null;

        for (var place = 0; place <= 20; place++)
        {
            watch = RideWatch.Follow(watch, _plan, new LivePoint(new Place(23.05 + (place * step), 90.01), Accuracy, false, _at.AddSeconds(place * 10)), _rule);
        }

        watch!.Doubt.ShouldBe(isNoticed ? RideDoubt.OtherRoad : null);
    }

    [Fact]
    public void A_short_way_around_and_a_way_without_a_line_are_normal()
    {
        var away = Move(null, _plan, 0.01, 0, 2);
        away.Doubt.ShouldBeNull();
        Move(Move(away, _plan, 0.0001, 3, 3), _plan, 0.01, 4, 5).Doubt.ShouldBeNull();
        Move(null, _plan with { Metres = null, Line = [] }, 0.01, 0, 8).Doubt.ShouldBeNull();

        static RideWatch Move(RideWatch? watch, RoadPlan plan, double aside, int from, int to)
        {
            for (var step = from * 6; step <= to * 6; step++)
            {
                watch = RideWatch.Follow(
                    watch, plan, new LivePoint(new Place(23.02 - (step * 0.0009), 90 + aside), Accuracy, false, _at.AddSeconds(step * 10)), _rule);
            }

            return watch!;
        }
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public async Task Both_are_asked_about_a_stop_unless_others_stand_there_too(int others, bool isTold)
    {
        await using var app = Open(out var heard);
        using var ride = await RideAsync(app);
        var east = 90 + (others * 0.05);
        app.Roads.Ride = new AskedRide([new Place(23, east), new Place(23.1, east)], [new Place(23, east), new Place(23.1, east)], 11_000, 1500);

        for (var other = 0; other < others; other++)
        {
            using var phone = await Pair.MeetAsync(app);
            await phone.Rider.DoAsync<LiveTrip>("/trips/place", phone.At(new Place(23.0201, east), isStanding: true));
        }

        await StandAsync(app, ride, 40, east);

        var told = heard.Of<TripLooksUnusual>();
        told.Count.ShouldBe(isTold ? 1 : 0);

        if (isTold)
        {
            (told[0].TripId, told[0].CustomerId, told[0].RiderId, told[0].Doubt, told[0].Latitude)
                .ShouldBe((ride.TripId, ride.CustomerId, ride.RiderId, TripDoubt.LongStop, 23.02));
        }
    }

    [Fact]
    public async Task Without_the_plan_of_the_ride_nobody_is_asked()
    {
        await using var app = Open(out var heard);
        using var ride = await RideAsync(app);
        app.Roads.Ride = null;

        await StandAsync(app, ride, 40);

        heard.Of<TripLooksUnusual>().ShouldBeEmpty();
    }

    [Fact]
    public async Task A_changed_ride_is_watched_on_its_new_way()
    {
        await using var app = Open(out var heard);
        using var ride = await RideAsync(app);
        await StandAsync(app, ride, 10);
        app.Roads.Ride = new AskedRide([_start, new Place(23.02, 90)], [_start, new Place(23.02, 90)], 2200, 300);

        await ride.HearAsync<TripRouteChangedConsumer, TripRouteChanged>(
            new TripRouteChanged(ride.TripId, ride.CustomerId, ride.RiderId, app.Clock.GetUtcNow()));
        await StandAsync(app, ride, 40);

        heard.Of<TripLooksUnusual>().ShouldBeEmpty();
    }

    private static RideWatch Stand(RideWatch? watch, Place place, int fromMinute, int toMinute)
    {
        for (var second = fromMinute * 60; second <= toMinute * 60; second += 30)
        {
            watch = RideWatch.Follow(watch, _plan, new LivePoint(place, Accuracy, true, _at.AddSeconds(second)), _rule);
        }

        return watch!;
    }

    private static async Task<Pair> RideAsync(TrackingApp app)
    {
        await app.SetAsync("watch.stop_minutes", "3");
        await app.SetAsync("places.fresh_seconds", "600");
        app.Roads.Ride = new AskedRide([_start, _goal], [_start, _goal], (int)(MetresInDegree / 10), 1500);
        var ride = await Pair.MeetAsync(app);
        await ride.StartAsync(0);
        return ride;
    }

    private static async Task StandAsync(TrackingApp app, Pair ride, int times, double east = 90)
    {
        for (var time = 0; time < times; time++)
        {
            await ride.Rider.DoAsync<LiveTrip>("/trips/place", ride.At(new Place(23.02, east), isStanding: true));
            app.Clock.Move(TimeSpan.FromSeconds(5));
        }
    }

    private TrackingApp Open(out HeardEvents heard)
    {
        heard = new HeardEvents();
        return new TrackingApp(containers) { Heard = heard };
    }
}
