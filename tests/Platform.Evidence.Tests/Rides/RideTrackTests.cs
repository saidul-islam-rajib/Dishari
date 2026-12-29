using Platform.Dangers;
using Platform.Evidence.Domain.Rides;

namespace Platform.Evidence.Tests.Rides;

public sealed class RideTrackTests
{
    private const int LongestGap = 4000;

    private static readonly Place _start = new(23.7, 90.4);

    private static TrackPoint At(long ms, double latitude, int? direction = 0, double? speed = 10, bool pretended = false) =>
        new(ms, latitude, 90.4, 5 + (ms / 1000), speed, direction, pretended);

    private static TrackPoint? Find(long ms, params TrackPoint[] points) => new RideTrack(points, LongestGap).PointAt(ms);

    [Fact]
    public void A_moment_between_two_points_lies_on_the_line_between_them()
    {
        var found = Find(1250, At(2000, 23.7002, 20, 12), At(1000, 23.7001)).ShouldNotBeNull();
        new Place(found.Latitude, found.Longitude).MetresTo(_start).ShouldBe(13.9, 0.2);
        (found.AccuracyMetres, found.Speed, found.Direction, found.Pretended).ShouldBe((7, 10.5, 0, false));
        Find(1750, At(1000, 23.7001), At(2000, 23.7002, 20))!.Direction.ShouldBe(20);
    }

    [Fact]
    public void A_moment_outside_the_route_or_in_a_long_gap_has_no_place()
    {
        TrackPoint[] points = [At(1000, 23.7), At(5000, 23.7004), At(9001, 23.7008)];
        Find(999, points).ShouldBeNull();
        Find(3000, points).ShouldNotBeNull();
        Find(7000, points).ShouldBeNull();
        Find(9001, points).ShouldBe(points[2]);
        Find(9002, points).ShouldBeNull();
        Find(0).ShouldBeNull();
    }

    [Fact]
    public void What_one_point_does_not_know_comes_from_the_other()
    {
        var found = Find(1500, At(1000, 23.7, null, null), At(2000, 23.7001, 90, 8, pretended: true)).ShouldNotBeNull();
        (found.Speed, found.Direction, found.Pretended).ShouldBe((8, 90, true));
        Find(1500, At(1000, 23.7, 30, 6), At(2000, 23.7001, null, null))!.Speed.ShouldBe(6);
    }
}
