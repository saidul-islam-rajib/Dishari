using Platform.Dangers;
using Platform.Live.Domain.Dangers;
using Platform.Live.Domain.Roads;
using Platform.Live.Infrastructure.Dangers;
using static Platform.Live.Tests.Roads.RoadSamples;

namespace Platform.Live.Tests.Roads;

public sealed class RoadLearnerTests
{
    private static readonly DateTimeOffset _now = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private readonly RoadLearner _learner = new(DangerRuleFile.Read().Limits.Roads, DangerRuleFile.Read().Area);
    private readonly List<RoadLine> _known = [];

    [Fact]
    public void A_straight_ride_becomes_a_line_of_two_points()
    {
        var line = Learn(Ride(North())).New.ShouldHaveSingleItem();

        line.Points.Count.ShouldBe(2);
        line.Points[0].MetresTo(Start).ShouldBeLessThan(1);
        line.Points[1].MetresTo(Start.Move(0, 500)).ShouldBeLessThan(1);
        (line.Road, line.Height, line.Rides, line.Version).ShouldBe((RoadKind.Main, RoadHeight.Ground, 1, 1));
    }

    [Fact]
    public void A_bend_is_kept()
    {
        var corner = Start.Move(0, 300);
        var ride = North(290).Concat(Enumerable.Range(0, 30).Select(step => corner.Move(step * 10, 0)));

        var line = Learn(Ride(ride)).New.ShouldHaveSingleItem();

        line.Points.Min(point => point.MetresTo(corner)).ShouldBeLessThan(8);
    }

    [Fact]
    public void Two_rides_on_one_road_make_one_better_line()
    {
        Learn(Ride(North(east: 4)));
        var learned = Learn(Ride(North(east: -2)));

        learned.New.ShouldBeEmpty();
        var line = learned.Better.ShouldHaveSingleItem();
        line.Rides.ShouldBe(2);
        line.Points.ShouldAllBe(point => Math.Abs(EastOf(point) - 1) < 0.3);
    }

    [Fact]
    public void Many_shaky_rides_come_closer_to_the_road_than_one()
    {
        for (var seed = 1; seed <= 12; seed++)
        {
            Learn(Ride(North(error: 5, seed: seed)));
        }

        var line = _known.ShouldHaveSingleItem();
        line.Rides.ShouldBe(12);
        line.Points.Average(point => Math.Abs(EastOf(point))).ShouldBeLessThan(1.5);
    }

    [Fact]
    public void Two_parallel_roads_stay_separate()
    {
        Learn(Ride(North()));
        Learn(Ride(North(east: 12))).New.Count.ShouldBe(1);
        Learn(Ride(North(east: 5), RoadKind.ServiceLane)).New.Count.ShouldBe(1);
        _known.Count.ShouldBe(3);
    }

    [Fact]
    public void The_other_way_on_one_road_is_another_line()
    {
        Learn(Ride(North()));
        Learn(Ride(North().Reverse())).New.Count.ShouldBe(1);
    }

    [Fact]
    public void A_ramp_leaves_the_road_and_the_flyover_is_its_own_line()
    {
        Learn(Ride(North(1000)));
        var ramp = Enumerable.Range(0, 10).Select(step => Start.Move(step * 1.5, 300 + (step * 10)));
        var top = Enumerable.Range(0, 40).Select(step => Start.Move(0, 400 + (step * 10)));

        var learned = Learn(Ride(North(290)), Ride(ramp.Concat(top), height: RoadHeight.Raised, startsAt: 30));

        learned.Better.ShouldHaveSingleItem().Height.ShouldBe(RoadHeight.Ground);
        learned.New.ShouldHaveSingleItem().Height.ShouldBe(RoadHeight.Raised);
        _known.Count.ShouldBe(2);
    }

    [Fact]
    public void A_ride_that_goes_further_adds_only_the_new_part()
    {
        Learn(Ride(North(300)));
        var added = Learn(Ride(North(600))).New.ShouldHaveSingleItem();

        added.Points[0].MetresTo(Start.Move(0, 300)).ShouldBeLessThan(12);
        added.Points[^1].MetresTo(Start.Move(0, 600)).ShouldBeLessThan(1);
    }

    [Fact]
    public void Riding_round_a_block_twice_makes_one_round()
    {
        Place[] corners = [Start, Start.Move(0, 200), Start.Move(200, 200), Start.Move(200, 0), Start];
        var round = corners.Zip(corners.Skip(1)).SelectMany(side => Enumerable.Range(0, 20).Select(step => new Place(
            side.First.Latitude + ((side.Second.Latitude - side.First.Latitude) * step / 20),
            side.First.Longitude + ((side.Second.Longitude - side.First.Longitude) * step / 20)))).ToArray();

        var learned = Learn(Ride(round.Concat(round)));

        learned.New.Sum(LengthOf).ShouldBeInRange(700, 860);
    }

    [Fact]
    public void Bad_positions_jumps_and_standing_still_are_left_out()
    {
        var good = North().ToArray();
        RideFix[] fixes =
        [
            .. Ride(good).Fixes.Select((fix, index) => index switch
            {
                10 => fix with { AccuracyMetres = 60, Longitude = fix.Longitude + 0.001 },
                20 => fix with { Longitude = fix.Longitude + 0.01 },
                21 => fix with { Latitude = double.NaN },
                22 => fix with { AccuracyMetres = -1 },
                _ => fix,
            }),
            .. Enumerable.Range(51, 60).Select(second => new RideFix(good[^1].Latitude, good[^1].Longitude, 4, second)),
        ];

        var line = Learn(new RidePart(RoadKind.Main, RoadHeight.Ground, [.. fixes.Reverse()])).New.ShouldHaveSingleItem();

        line.Points.ShouldAllBe(point => Math.Abs(EastOf(point)) < 1);
        LengthOf(line).ShouldBe(500, 2);
    }

    [Fact]
    public void A_long_gap_is_never_joined_by_a_straight_line()
    {
        var after = Ride(North(300, from: 1000), startsAt: 200);
        var part = Ride(North(300)) with { };
        var learned = Learn(part with { Fixes = [.. part.Fixes, .. after.Fixes] });

        learned.New.Count.ShouldBe(2);
        learned.New.Sum(LengthOf).ShouldBe(600, 5);
    }

    [Fact]
    public void A_place_that_stays_elsewhere_after_a_jump_starts_a_new_line()
    {
        var part = Ride(North(300).Concat(North(300, east: 3000)));
        Learn(part).New.Count.ShouldBe(2);
    }

    [Fact]
    public void Pretended_positions_teach_nothing()
    {
        var ride = Ride(North());
        var pretended = ride with { Fixes = [.. ride.Fixes.Select(fix => fix with { Pretended = true })] };

        Learn(ride).New.ShouldHaveSingleItem();
        Learn(pretended).New.ShouldBeEmpty();
    }

    [Fact]
    public void Too_short_too_unsure_or_outside_teaches_nothing()
    {
        Learn(Ride([])).New.ShouldBeEmpty();
        Learn(Ride([Start])).New.ShouldBeEmpty();
        Learn(Ride(North(40))).New.ShouldBeEmpty();
        Learn(Ride(North(), accuracy: 30)).New.ShouldBeEmpty();
        Learn(Ride(North().Select(place => place with { Longitude = place.Longitude + 2 }))).New.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(2, 0)]
    [InlineData(3, -3)]
    public void A_ride_in_any_lane_gives_the_same_middle_line(int lane, double east)
    {
        var line = Learn(Ride(North()) with { Kept = new KeptLane(3, lane) }).New.ShouldHaveSingleItem();

        line.Points.ShouldAllBe(point => Math.Abs(EastOf(point) - east) < 0.1);
        line.Lanes.ShouldBe(new RoadLanes(3, 3, 1));
    }

    [Fact]
    public void Rides_in_different_lanes_make_one_line_in_the_middle()
    {
        Learn(Ride(North(east: -3)) with { Kept = new KeptLane(3, 1) });
        Learn(Ride(North(east: 3)) with { Kept = new KeptLane(3, 3) }).Better.ShouldHaveSingleItem();

        var line = _known.ShouldHaveSingleItem();
        line.Points.ShouldAllBe(point => Math.Abs(EastOf(point)) < 0.1);
        (line.Rides, line.Lanes!.Rides).ShouldBe((2, 2));
    }

    [Fact]
    public void A_ride_that_told_its_lane_replaces_a_line_without_lanes()
    {
        Learn(Ride(North(east: 4)));
        Learn(Ride(North(east: 1.5)) with { Kept = new KeptLane(2, 2) });

        var line = _known.ShouldHaveSingleItem();
        line.Points.ShouldAllBe(point => Math.Abs(EastOf(point)) < 0.1);
        (line.Rides, line.Lanes).ShouldBe((2, new RoadLanes(2, 3, 1)));
    }

    [Fact]
    public void A_ride_that_told_no_lane_never_moves_a_line_with_lanes()
    {
        Learn(Ride(North()) with { Kept = new KeptLane(1, 1) });
        Learn(Ride(North(east: 5)));

        var line = _known.ShouldHaveSingleItem();
        line.Points.ShouldAllBe(point => Math.Abs(EastOf(point)) < 0.1);
        (line.Rides, line.Lanes!.Rides).ShouldBe((2, 1));
    }

    [Fact]
    public void A_ride_on_a_part_of_a_line_changes_no_lanes()
    {
        Learn(Ride(North(1000)));
        Learn(Ride(North(300)) with { Kept = new KeptLane(3, 2) });
        _known.ShouldHaveSingleItem().Lanes.ShouldBeNull();

        Learn(Ride(North(1000)) with { Kept = new KeptLane(3, 2) });
        Learn(Ride(North(300)) with { Kept = new KeptLane(3, 2) });
        Learn(Ride(North(300, east: 5)) with { Kept = new KeptLane(2, 1) });
        var line = _known.ShouldHaveSingleItem();
        line.Lanes.ShouldBe(new RoadLanes(3, 3, 1));
        line.Points.ShouldAllBe(point => Math.Abs(EastOf(point)) < 0.1);
    }

    [Fact]
    public void A_road_that_got_another_number_of_lanes_is_learned_again()
    {
        Learn(Ride(North()) with { Kept = new KeptLane(2, 1) });
        Learn(Ride(North()) with { Kept = new KeptLane(4, 1) });

        _known.ShouldHaveSingleItem().Lanes.ShouldBe(new RoadLanes(4, 3, 1));
    }

    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(6, 6, true)]
    [InlineData(0, 0, false)]
    [InlineData(2, 3, false)]
    [InlineData(2, 0, false)]
    [InlineData(7, 1, false)]
    public void A_lane_lies_on_the_road(int lanes, int lane, bool expected) =>
        new KeptLane(lanes, lane).IsOnRoad(6).ShouldBe(expected);

    [Fact]
    public void A_long_line_belongs_to_every_area_it_crosses()
    {
        var line = RoadLine.Create(
            new RoadLineId(Guid.CreateVersion7()),
            RoadKind.Main,
            RoadHeight.Ground,
            [new Place(23.71, 90.41), new Place(23.77, 90.41)],
            _now);

        line.CellsOf(0.02).Order().ShouldBe(["1185_4520", "1186_4520", "1187_4520", "1188_4520"]);
        Should.Throw<ArgumentException>(() => line.Learn([Start], _now));
    }

    private static double EastOf(Place place) => (place.Longitude - Start.Longitude) * 111_195.08 * Math.Cos(double.DegreesToRadians(23.78));

    private static double LengthOf(RoadLine line) =>
        line.Points.Zip(line.Points.Skip(1), (from, to) => from.MetresTo(to)).Sum();

    private LearnedRoads Learn(params RidePart[] parts)
    {
        var learned = _learner.Learn(parts, _known, Guid.CreateVersion7, _now);
        _known.AddRange(learned.New);
        return learned;
    }
}
