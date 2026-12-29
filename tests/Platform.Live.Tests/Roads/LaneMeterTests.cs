using Platform.Dangers;
using Platform.Live.Domain.Dangers;
using Platform.Live.Domain.Roads;
using Platform.Live.Infrastructure.Dangers;
using static Platform.Live.Tests.Roads.RoadSamples;

namespace Platform.Live.Tests.Roads;

public sealed class LaneMeterTests
{
    private static readonly LaneTrust _trust = new(0.95, 3);
    private readonly LaneMeter _meter = new(DangerRuleFile.Read().Limits.Roads, _trust);

    [Theory]
    [InlineData(-3, 1, true)]
    [InlineData(3, 3, true)]
    [InlineData(3, 1, false)]
    public void An_exact_position_is_sure_and_right_or_wrong(double east, int lane, bool isRight)
    {
        var score = Measure(Told(Ride(North(east: east), accuracy: 0.5), 3, lane));

        score.ShouldBe(isRight ? new LaneScore(51, 0, 0, 0) : new LaneScore(0, 51, 0, 0));
    }

    [Fact]
    public void A_usual_phone_is_unsure_and_its_best_guess_is_counted()
    {
        Measure(Told(Ride(North(east: -3), accuracy: 5), 3, 1)).ShouldBe(new LaneScore(0, 0, 51, 0));
        Measure(Told(Ride(North(east: 0), accuracy: 5), 3, 1)).ShouldBe(new LaneScore(0, 0, 0, 51));
    }

    [Fact]
    public void A_ride_the_other_way_is_measured_against_its_own_line_only()
    {
        Measure(Told(Ride(North(east: -3).Reverse(), accuracy: 0.5), 3, 1)).ShouldBe(LaneScore.Nothing);
    }

    [Fact]
    public void Nothing_is_measured_without_a_told_lane_or_a_line_with_the_same_lanes()
    {
        var ride = Ride(North(), accuracy: 0.5);

        Measure(ride).ShouldBe(LaneScore.Nothing);
        Measure(Told(ride, 2, 1)).ShouldBe(LaneScore.Nothing);
        Measure(Told(ride with { Road = RoadKind.Alley }, 3, 2)).ShouldBe(LaneScore.Nothing);
        Measure(Told(ride with { Height = RoadHeight.Raised }, 3, 2)).ShouldBe(LaneScore.Nothing);
        Measure(Told(Ride(North(east: 30)), 3, 2)).ShouldBe(LaneScore.Nothing);
        Measure(Told(ride with { Fixes = [.. ride.Fixes.Take(1)] }, 3, 2)).ShouldBe(LaneScore.Nothing);
        _meter.Measure([Told(ride, 3, 2)], [Line(null)]).ShouldBe(LaneScore.Nothing);
    }

    [Fact]
    public void Bad_and_pretended_positions_and_a_standing_rider_are_left_out()
    {
        var ride = Ride(North(), accuracy: 0.5);
        RideFix[] fixes =
        [
            .. ride.Fixes.Select((fix, index) => index switch
            {
                < 10 => fix with { Pretended = true },
                < 20 => fix with { AccuracyMetres = 40 },
                _ => fix,
            }),
        ];

        Measure(Told(ride with { Fixes = fixes }, 3, 2)).ShouldBe(new LaneScore(31, 0, 0, 0));
        Measure(Told(Ride(Enumerable.Repeat(Start, 20), accuracy: 0.5), 3, 2)).ShouldBe(LaneScore.Nothing);
    }

    private static RoadLine Line(RoadLanes? lanes) => RoadLine.Create(
        new RoadLineId(Guid.CreateVersion7()),
        RoadKind.Main,
        RoadHeight.Ground,
        [Start.Move(0, -20), Start.Move(0, 600)],
        default,
        lanes);

    private static RidePart Told(RidePart ride, int lanes, int lane) => ride with { Kept = new KeptLane(lanes, lane) };

    private LaneScore Measure(RidePart ride) => _meter.Measure([ride], [Line(new RoadLanes(3, 3, 100))]);
}
