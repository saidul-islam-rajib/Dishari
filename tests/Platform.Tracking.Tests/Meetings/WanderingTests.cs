using Platform.Dangers;
using Platform.Tracking.Domain.Meetings;

namespace Platform.Tracking.Tests.Meetings;

public sealed class WanderingTests
{
    private static readonly WanderRule _rule = new(50, 300, 30, 3);
    private static readonly RoadPlan _plan = new(Guid.CreateVersion7(), At(0), At(0), false, [], null, null);

    [Fact]
    public void Walking_to_the_pickup_makes_no_second_place() =>
        Walk(200, 150, 120, 125, 90, 60, 20).IsAway.ShouldBeFalse();

    [Fact]
    public void Moving_away_makes_one_after_some_good_places()
    {
        Walk(0, 60, 70).IsAway.ShouldBeFalse();
        Walk(0, 60, 70, 80).IsAway.ShouldBeTrue();
        Walk(200, 100, 160, 170, 180).IsAway.ShouldBeTrue();
    }

    [Fact]
    public void One_jump_makes_none() => Walk(0, 90, 10, 90, 10, 90).IsAway.ShouldBeFalse();

    [Fact]
    public void It_stays_until_the_customer_is_back()
    {
        Walk(0, 80, 80, 80, 60).IsAway.ShouldBeTrue();
        Walk(0, 80, 80, 80, 40).IsAway.ShouldBeFalse();
    }

    [Fact]
    public void A_place_with_a_large_error_changes_nothing()
    {
        var before = Walk(0, 80, 80);

        Wandering.Follow(before, At(0), Customer(80) with { AccuracyMetres = 31 }, _rule).ShouldBe(before);
        Wandering.Follow(null, At(0), Customer(80) with { AccuracyMetres = 31 }, _rule).ShouldBeNull();
    }

    [Fact]
    public void The_road_leads_to_a_customer_who_stands()
    {
        var away = Walk(0, 100, 100, 100);

        away.ChooseTarget(_plan, Customer(100, true), false, _rule).ShouldBe(At(100));
        away.ChooseTarget(_plan, Customer(100), false, _rule).ShouldBe(At(0));
        away.ChooseTarget(_plan with { Target = At(100) }, Customer(180), false, _rule).ShouldBe(At(100));
        away.ChooseTarget(_plan with { Target = At(100) }, Customer(115, true), false, _rule).ShouldBe(At(100));
        away.ChooseTarget(_plan with { Target = At(100) }, Customer(180, true), true, _rule).ShouldBe(At(0));
        away.ChooseTarget(_plan with { Target = At(100) }, null, false, _rule).ShouldBe(At(0));
        Walk(0, 10).ChooseTarget(_plan, Customer(10, true), false, _rule).ShouldBe(At(0));
    }

    [Fact]
    public void Very_far_away_the_pickup_stays_until_a_new_one_is_agreed()
    {
        var far = Walk(0, 301, 301, 301);

        far.IsFar(_rule).ShouldBeTrue();
        far.ChooseTarget(_plan, Customer(301, true), false, _rule).ShouldBe(At(0));
        Walk(400, 390).IsFar(_rule).ShouldBeFalse();
    }

    private static Wandering Walk(params double[] metres) =>
        metres.Aggregate((Wandering?)null, (before, one) => Wandering.Follow(before, At(0), Customer(one), _rule))!;

    private static LivePoint Customer(double metres, bool isStanding = false) => new(At(metres), 5, isStanding, default);

    private static Place At(double metres) => new(23 + (metres / Place.MetresPerDegree), 90);
}
