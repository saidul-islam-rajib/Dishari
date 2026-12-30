using Platform.Dangers;
using Platform.Tracking.Domain.Meetings;

namespace Platform.Tracking.Tests.Meetings;

public sealed class ApproachTests
{
    private static readonly ApproachRule _rule = new(50, 30, TimeSpan.FromSeconds(60), 300);
    private static readonly DateTimeOffset _start = new(2027, 1, 1, 6, 0, 0, TimeSpan.Zero);
    private static readonly RoadPlan _plan = new(Guid.CreateVersion7(), At(0), At(0), false, [At(2000), At(0)], 2600, 260);

    [Fact]
    public void The_distance_follows_the_road_and_not_a_straight_line()
    {
        var approach = Follow(null, 1000, 0);

        approach.Metres.ShouldBe(1300, 1);
        approach.TimeLeft!.Value.TotalSeconds.ShouldBe(130, 1);
        approach.IsAbout.ShouldBeFalse();
        approach.Step.ShouldBe(ApproachStep.Coming);
    }

    [Fact]
    public void Without_a_road_the_distance_is_about()
    {
        var plan = _plan with { Line = [], Metres = null, Seconds = null };

        var approach = Approach.Follow(null, plan, Rider(1000, 0), null, _rule);

        approach.Metres.ShouldBe(1000, 1);
        (approach.IsAbout, approach.TimeLeft).ShouldBe((true, null));
        plan.IsLeft(At(1000), 80).ShouldBeTrue();
    }

    [Theory]
    [InlineData(59, ApproachStep.Coming)]
    [InlineData(60, ApproachStep.Standing)]
    public void Standing_counts_from_the_first_moment_after_the_set_time(int seconds, ApproachStep expected)
    {
        var moving = Follow(Follow(null, 1500, 0), 1000, 40);
        var later = Follow(moving, 1010, 40 + seconds);

        later.Step.ShouldBe(expected);
        later.Since.ShouldBe(_start.AddSeconds(expected == ApproachStep.Standing ? 40 : 0));
        Follow(later, 900, 45 + seconds).Step.ShouldBe(ApproachStep.Coming);
    }

    [Fact]
    public void Each_new_step_is_later_than_the_one_before()
    {
        var first = Follow(null, 1000, 0);

        Follow(first, 1000, 60).Since.ShouldBeGreaterThan(first.Since);
    }

    [Theory]
    [InlineData(1200, ApproachStep.Coming)]
    [InlineData(1300, ApproachStep.WrongWay)]
    public void A_rider_who_gets_farther_away_goes_another_way(double metres, ApproachStep expected) =>
        Follow(Follow(null, 1000, 0), metres, 30).Step.ShouldBe(expected);

    [Fact]
    public void A_new_target_starts_the_measure_again()
    {
        var before = Follow(null, 500, 0);
        var plan = _plan with { Target = At(-1000), Line = [At(500), At(-1000)] };

        Approach.Follow(before, plan, Rider(400, 20), null, _rule).Step.ShouldBe(ApproachStep.Coming);
    }

    [Fact]
    public void An_arrived_rider_stays_arrived_when_GPS_shakes()
    {
        var arrived = Follow(null, 45, 0);

        arrived.Step.ShouldBe(ApproachStep.AtPickup);
        Follow(arrived, 90, 300).Step.ShouldBe(ApproachStep.AtPickup);
        Follow(arrived, 130, 300).Step.ShouldBe(ApproachStep.Coming);
        Follow(null, 90, 0).Step.ShouldBe(ApproachStep.Coming);
    }

    [Theory]
    [InlineData(true, ApproachStep.AtPickup)]
    [InlineData(false, ApproachStep.Coming)]
    public void Beside_the_customer_counts_only_when_the_road_leads_there(bool leads, ApproachStep expected) =>
        Approach.Follow(null, _plan with { LeadsToCustomer = leads }, Rider(200, 0), At(210), _rule).Step.ShouldBe(expected);

    private static Approach Follow(Approach? before, double metres, int seconds) =>
        Approach.Follow(before, _plan, Rider(metres, seconds), null, _rule);

    private static LivePoint Rider(double metres, int seconds) => new(At(metres), 5, false, _start.AddSeconds(seconds));

    private static Place At(double metres) => new(23 + (metres / Place.MetresPerDegree), 90);
}
