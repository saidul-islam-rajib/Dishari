using Platform.Dangers;
using Platform.Rides.Domain.Work;

namespace Platform.Rides.Tests.Work;

public sealed class RiderRuleTests
{
    private static readonly DateTimeOffset _start = new(2027, 1, 10, 6, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly _day = new(2027, 1, 10);
    private static readonly WorkLimits _limits = new(TimeSpan.FromHours(8), TimeSpan.FromHours(12), TimeSpan.FromHours(6));

    [Theory]
    [InlineData(0, WorkState.Online)]
    [InlineData(479, WorkState.Online)]
    [InlineData(480, WorkState.RestSoon)]
    [InlineData(719, WorkState.RestSoon)]
    [InlineData(720, WorkState.MustRest)]
    public void Long_work_warns_first_and_then_stops(int minutes, WorkState expected)
    {
        var rider = Create();
        rider.GoOnline(null, _start, _limits);
        rider.StateAt(_start.AddMinutes(minutes), _day, _limits).ShouldBe(expected);
    }

    [Fact]
    public void Short_breaks_add_up_and_only_a_long_rest_starts_again()
    {
        var rider = Create();
        rider.GoOnline(null, _start, _limits);
        rider.GoOffline(_start.AddHours(7));
        rider.GoOnline(null, _start.AddHours(12), _limits);
        rider.WorkedAt(_start.AddHours(13), _limits).ShouldBe(TimeSpan.FromHours(8));
        rider.GoOffline(_start.AddHours(17));
        rider.StateAt(_start.AddHours(17), _day, _limits).ShouldBe(WorkState.MustRest);
        rider.RestsUntil(_limits).ShouldBe(_start.AddHours(23));
        rider.StateAt(_start.AddHours(23).AddSeconds(-1), _day, _limits).ShouldBe(WorkState.MustRest);
        rider.StateAt(_start.AddHours(23), _day, _limits).ShouldBe(WorkState.Offline);
        rider.GoOnline(null, _start.AddHours(23), _limits);
        rider.WorkedAt(_start.AddHours(23), _limits).ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void Going_online_twice_counts_the_time_once()
    {
        var rider = Create();
        var second = Guid.NewGuid();
        rider.GoOnline(Guid.NewGuid(), _start, _limits);
        rider.GoOnline(second, _start.AddHours(1), _limits);
        rider.WorkedAt(_start.AddHours(2), _limits).ShouldBe(TimeSpan.FromHours(2));
        rider.PhoneSession.ShouldBe(second);
        rider.GoOffline(_start.AddHours(2));
        rider.GoOffline(_start.AddHours(3));
        rider.WorkedBefore.ShouldBe(TimeSpan.FromHours(2));
        rider.OfflineSince.ShouldBe(_start.AddHours(2));
    }

    [Fact]
    public void A_sign_from_before_the_start_counts_no_time()
    {
        var rider = Create();
        rider.GoOnline(null, _start, _limits);
        rider.GoOffline(_start.AddMinutes(-1));
        rider.WorkedBefore.ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void Papers_decide_and_an_older_message_changes_nothing()
    {
        var rider = Create(new RiderStanding(true, "Motorbike", 1, _day, null, 2));
        rider.StateAt(_start, _day, _limits).ShouldBe(WorkState.Offline);
        rider.StateAt(_start, _day.AddDays(1), _limits).ShouldBe(WorkState.NotAllowed);
        rider.GoOnline(null, _start, _limits);
        rider.Learn(new RiderStanding(false, null, 0, null, null, 2), _start);
        rider.IsOnline.ShouldBeTrue();
        rider.Learn(new RiderStanding(false, null, 0, null, null, 3), _start.AddHours(1));
        rider.IsOnline.ShouldBeFalse();
        rider.WorkedBefore.ShouldBe(TimeSpan.FromHours(1));
        rider.StateAt(_start, _day, _limits).ShouldBe(WorkState.NotAllowed);
        new RiderStanding(true, null, 0, null, null, 1).AllowsOn(_day).ShouldBeFalse();
    }

    [Fact]
    public void The_wish_for_women_ends_when_the_papers_no_longer_say_so()
    {
        var rider = Create(new RiderStanding(true, "Motorbike", 1, null, true, 1));
        rider.Choose(new WorkChoices(OnlyWomen: true));
        rider.Learn(new RiderStanding(true, "Scooter", 1, null, true, 2), _start);
        rider.Choices.OnlyWomen.ShouldBeTrue();
        rider.Learn(new RiderStanding(true, "Scooter", 1, null, null, 3), _start);
        rider.Choices.OnlyWomen.ShouldBeFalse();
    }

    [Theory]
    [InlineData(0.03, true)]
    [InlineData(0.07, true)]
    [InlineData(0.071, false)]
    [InlineData(0.15, false)]
    public void A_ride_home_ends_clearly_nearer_to_home(double goal, bool isOnTheWay)
    {
        var home = new WayHome(new Place(0, 0), _day, 0);
        home.IsOnTheWay(new Place(0, 0.1), new Place(0, goal), 30).ShouldBe(isOnTheWay);
        home.WithoutGoal().IsOnTheWay(new Place(0, 0.1), new Place(0, goal), 30).ShouldBeTrue();
    }

    [Fact]
    public void Rides_home_are_counted_for_each_day_and_end_with_the_work()
    {
        var rider = Create();
        rider.CountTripHome(_day);
        rider.Home.ShouldBeNull();
        rider.GoOnline(null, _start, _limits);
        rider.HeadHome(new Place(1, 1), _day);
        rider.CountTripHome(_day);
        rider.HeadHome(new Place(2, 2), _day);
        rider.Home!.UsedOn(_day).ShouldBe(1);
        rider.Home.UsedOn(_day.AddDays(1)).ShouldBe(0);
        rider.GoOffline(_start.AddHours(1));
        (rider.Home.Goal, rider.Home.Used).ShouldBe((null, 1));
        rider.HeadHome(new Place(2, 2), _day.AddDays(1));
        rider.Home.Used.ShouldBe(0);
    }

    [Fact]
    public void A_notice_is_about_rides_that_touch_its_area_until_its_end()
    {
        var notice = new RiskNotice(new RiskNoticeId(Guid.CreateVersion7()), "Flood", [new(0, 0), new(0, 1), new(1, 1), new(1, 0)], _start);
        notice.IsAbout([new Place(5, 5), new Place(0.5, 0.5)], _start.AddSeconds(-1)).ShouldBeTrue();
        notice.IsAbout([new Place(5, 5), new Place(0.5, 0.5)], _start).ShouldBeFalse();
        notice.IsAbout([new Place(5, 5)], _start.AddSeconds(-1)).ShouldBeFalse();
        notice.End(_start.AddHours(1));
        notice.Until.ShouldBe(_start);
        notice.End(_start.AddHours(-1));
        notice.Until.ShouldBe(_start.AddHours(-1));
    }

    private static Rider Create(RiderStanding? standing = null)
    {
        var rider = new Rider(new RiderId(Guid.CreateVersion7()));
        rider.Learn(standing ?? new RiderStanding(true, "Motorbike", 1, null, null, 1), _start);
        return rider;
    }
}
