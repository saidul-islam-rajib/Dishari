using Platform.Dangers;
using Platform.Tracking.Domain.Meetings;

namespace Platform.Tracking.Tests.Meetings;

public sealed class LiveTrackTests
{
    private static readonly JumpRule _rule = new(150, 100);
    private static readonly DateTimeOffset _start = new(2027, 1, 1, 6, 0, 0, TimeSpan.Zero);

    [Fact]
    public void The_first_place_and_each_possible_next_one_count()
    {
        var track = LiveTrack.Add(null, Point(0, 0), _rule);

        LiveTrack.Add(track, Point(200, 5), _rule).ShouldBe(new LiveTrack(Point(200, 5), null));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void A_place_that_comes_late_or_twice_changes_nothing(int seconds)
    {
        var track = LiveTrack.Add(null, Point(0, 0), _rule);

        LiveTrack.Add(track, Point(10, seconds), _rule).ShouldBe(track);
    }

    [Fact]
    public void A_jump_waits_until_the_next_place_agrees()
    {
        var track = LiveTrack.Add(null, Point(0, 0), _rule);
        var jumped = LiveTrack.Add(track, Point(3000, 5), _rule);

        jumped.Newest.ShouldBe(Point(0, 0));
        jumped.Doubted.ShouldBe(Point(3000, 5));
        LiveTrack.Add(jumped, Point(3040, 10), _rule).ShouldBe(new LiveTrack(Point(3040, 10), null));
        LiveTrack.Add(jumped, Point(30, 10), _rule).ShouldBe(new LiveTrack(Point(30, 10), null));
        LiveTrack.Add(jumped, Point(9000, 10), _rule).ShouldBe(new LiveTrack(Point(0, 0), Point(9000, 10)));
        LiveTrack.Add(jumped, Point(3040, 4), _rule).ShouldBe(jumped);
    }

    [Fact]
    public void After_a_long_silence_a_far_place_is_possible()
    {
        var track = LiveTrack.Add(null, Point(0, 0), _rule);

        LiveTrack.Add(track, Point(3000, 120), _rule).Newest.ShouldBe(Point(3000, 120));
    }

    [Fact]
    public void A_large_error_does_not_excuse_a_jump()
    {
        var track = LiveTrack.Add(null, Point(0, 0), _rule);

        LiveTrack.Add(track, Point(3000, 5) with { AccuracyMetres = 5000 }, _rule).Newest.ShouldBe(Point(0, 0));
    }

    private static LivePoint Point(double metres, int seconds) =>
        new(new Place(10 + (metres / Place.MetresPerDegree), 10), 5, false, _start.AddSeconds(seconds));
}
