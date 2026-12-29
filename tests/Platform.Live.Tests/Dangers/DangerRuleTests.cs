using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Live.Domain.Dangers;
using Platform.Live.Domain.DangerTypes;
using Platform.Live.Infrastructure.Dangers;
using Platform.Live.Infrastructure.DangerTypes;

namespace Platform.Live.Tests.Dangers;

public sealed class DangerRuleTests
{
    private static readonly DangerRules _rules = DangerRuleFile.Read();
    private static readonly Dictionary<string, DangerTypeDefinition> _types =
        new DangerTypeFile().All.ToDictionary(type => type.Key);

    [Fact]
    public void A_complete_hole_is_accepted() => Check(Create()).ShouldBeEmpty();

    [Fact]
    public void Corners_and_edges_belong_to_the_area_and_a_step_outside_does_not()
    {
        var square = new Area([new(10, 10), new(10, 20), new(20, 20), new(20, 10)]);

        square.Holds(new Place(10, 10)).ShouldBeTrue();
        square.Holds(new Place(20, 15)).ShouldBeTrue();
        square.Holds(new Place(15, 10)).ShouldBeTrue();
        square.Holds(new Place(15, 15)).ShouldBeTrue();
        square.Holds(new Place(9.9999, 15)).ShouldBeFalse();
        square.Holds(new Place(15, 20.0001)).ShouldBeFalse();
        square.Holds(new Place(20, 9)).ShouldBeFalse();
    }

    [Fact]
    public void A_dent_in_the_area_is_outside()
    {
        var dented = new Area([new(0, 0), new(0, 10), new(10, 10), new(5, 5), new(10, 0)]);

        dented.Holds(new Place(9, 5)).ShouldBeFalse();
        dented.Holds(new Place(5, 5)).ShouldBeTrue();
        dented.Holds(new Place(4, 5)).ShouldBeTrue();
    }

    [Fact]
    public void An_area_needs_three_real_corners()
    {
        Should.Throw<ArgumentException>(() => new Area([new(0, 0), new(0, 1)]));
        Should.Throw<ArgumentException>(() => new Area([new(0, 0), new(0, 1), new(91, 1)]));
    }

    [Theory]
    [InlineData(22.3569, 91.7832, DangerErrorCodes.OutsideArea)]
    [InlineData(0, 0, DangerErrorCodes.OutsideArea)]
    [InlineData(91, 90.4, DangerErrorCodes.WrongPlace)]
    [InlineData(23.8, 181, DangerErrorCodes.WrongPlace)]
    [InlineData(double.NaN, 90.4, DangerErrorCodes.WrongPlace)]
    [InlineData(23.8, double.PositiveInfinity, DangerErrorCodes.WrongPlace)]
    public void A_place_must_be_real_and_inside_dhaka(double latitude, double longitude, string code) =>
        Check(Create() with { Place = new Place(latitude, longitude) }).ShouldBe([code]);

    [Theory]
    [InlineData(null, true)]
    [InlineData(0, true)]
    [InlineData(359, true)]
    [InlineData(360, false)]
    [InlineData(-1, false)]
    public void A_direction_is_a_point_of_the_compass_or_both_ways(int? direction, bool accepted)
    {
        var details = Create() with { Direction = direction };

        Check(details).ShouldBe(accepted ? [] : [DangerErrorCodes.WrongDirection]);
        details.AffectsBothDirections.ShouldBe(direction is null);
    }

    [Theory]
    [InlineData(90, RoadLane.Left, true)]
    [InlineData(90, null, true)]
    [InlineData(null, null, true)]
    [InlineData(null, RoadLane.Right, false)]
    public void A_lane_needs_a_direction(int? direction, RoadLane? lane, bool accepted) =>
        Check(Create() with { Direction = direction, Lane = lane })
            .ShouldBe(accepted ? [] : [DangerErrorCodes.LaneWithoutDirection]);

    [Theory]
    [InlineData(RoadLane.Left, RoadLane.Left, RoadLane.Left)]
    [InlineData(RoadLane.Left, RoadLane.Right, null)]
    [InlineData(RoadLane.Left, null, null)]
    [InlineData(null, RoadLane.Middle, null)]
    public void Joined_dangers_keep_a_lane_only_when_they_agree(RoadLane? kept, RoadLane? other, RoadLane? expected) =>
        (Create() with { Lane = kept }).With(Create() with { Lane = other }).Lane.ShouldBe(expected);

    [Theory]
    [InlineData(350, 10, 20)]
    [InlineData(10, 350, 20)]
    [InlineData(0, 180, 180)]
    [InlineData(90, 90, 0)]
    [InlineData(359, 0, 1)]
    public void Directions_are_compared_across_north(int first, int second, int expected) =>
        Compass.Difference(first, second).ShouldBe(expected);

    [Fact]
    public void Distances_match_known_values()
    {
        new Place(23.78, 90.4).MetresTo(new Place(23.78, 90.4)).ShouldBe(0);
        new Place(0, 0).MetresTo(new Place(1, 0)).ShouldBe(111_195, 1);
        new Place(60, 10).MetresTo(new Place(60, 11)).ShouldBe(55_597, 3);
        new Place(0, 179.5).MetresTo(new Place(0, -179.5)).ShouldBe(111_195, 1);
        new Place(0, 0).MetresTo(new Place(0, 180)).ShouldBe(20_015_115, 10);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(300, true)]
    [InlineData(301, false)]
    [InlineData(0, false)]
    [InlineData(-5, false)]
    public void A_depth_stays_inside_its_limits(int depth, bool accepted) =>
        Check(Create() with { Size = new DangerSize(depth, null, null, false) })
            .ShouldBe(accepted ? [] : [DangerErrorCodes.WrongSize]);

    [Fact]
    public void Every_wrong_part_is_named_at_once()
    {
        var errors = _rules.Check(
            Create() with { Direction = 400, Size = new DangerSize(0, 0, 0, true), Note = new string('a', 501) },
            _types["pothole"]).Errors;

        errors.Select(error => error.Field).ShouldBe(["direction", "depthCm", "widthCm", "lengthCm", "note"]);
    }

    [Fact]
    public void Only_types_with_a_size_take_one()
    {
        Check(Create() with { Size = null }).ShouldBe([DangerErrorCodes.SizeNeeded]);
        Check(Create("rail_crossing")).ShouldBe([DangerErrorCodes.NoSize]);
        Check(Create("rail_crossing") with { Size = null }).ShouldBeEmpty();
    }

    [Fact]
    public void A_type_without_a_place_cant_be_put_on_the_map() =>
        Check(Create("too_fast") with { Size = null }).ShouldBe([DangerErrorCodes.NotPlaced]);

    [Fact]
    public void A_raised_road_or_a_near_road_needs_a_matching_road_line()
    {
        Create().NeedsRoadMatch.ShouldBeFalse();
        (Create() with { NearOtherRoad = true }).NeedsRoadMatch.ShouldBeTrue();
        (Create() with { Height = RoadHeight.Raised }).NeedsRoadMatch.ShouldBeTrue();
        (Create() with { Height = RoadHeight.Below }).NeedsRoadMatch.ShouldBeTrue();
    }

    private static string[] Check(DangerDetails details) =>
        [.. _rules.Check(details, _types[details.Type]).Errors.Select(error => error.Code)];

    private static DangerDetails Create(string type = "pothole") => new()
    {
        Type = type,
        Place = new Place(23.78, 90.4),
        Direction = 90,
        Size = new DangerSize(8, 40, 60, false),
        Note = "Beside a pretend shop",
    };
}
