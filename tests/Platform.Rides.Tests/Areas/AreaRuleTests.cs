using Platform.Dangers;
using Platform.Rides.Domain.Areas;

namespace Platform.Rides.Tests.Areas;

public sealed class AreaRuleTests
{
    private static readonly DateTime _sunday = new(2027, 1, 10);

    [Theory]
    [InlineData(8, 59, false)]
    [InlineData(9, 0, true)]
    [InlineData(17, 59, true)]
    [InlineData(18, 0, false)]
    public void Hours_begin_on_the_minute_and_end_on_the_minute(int hour, int minute, bool isOpen) =>
        Create(new OpeningHours(DayOfWeek.Sunday, new TimeOnly(9, 0), new TimeOnly(18, 0)))
            .IsOpenAt(_sunday.AddHours(hour).AddMinutes(minute)).ShouldBe(isOpen);

    [Theory]
    [InlineData(0, 21, false)]
    [InlineData(0, 22, true)]
    [InlineData(1, 0, true)]
    [InlineData(1, 1, true)]
    [InlineData(1, 2, false)]
    [InlineData(1, 22, false)]
    [InlineData(0, 1, false)]
    public void Hours_can_go_over_midnight(int days, int hour, bool isOpen) =>
        Create(new OpeningHours(DayOfWeek.Sunday, new TimeOnly(22, 0), new TimeOnly(2, 0)))
            .IsOpenAt(_sunday.AddDays(days).AddHours(hour)).ShouldBe(isOpen);

    [Fact]
    public void The_same_start_and_end_is_a_whole_day()
    {
        var area = Create(new OpeningHours(DayOfWeek.Sunday, TimeOnly.MinValue, TimeOnly.MinValue));
        area.IsOpenAt(_sunday).ShouldBeTrue();
        area.IsOpenAt(_sunday.AddDays(1).AddMinutes(-1)).ShouldBeTrue();
        area.IsOpenAt(_sunday.AddDays(1)).ShouldBeFalse();
    }

    [Fact]
    public void Without_hours_an_area_never_closes()
    {
        Create().IsOpenAt(_sunday).ShouldBeTrue();
        Create().OpensAfter(_sunday).ShouldBeNull();
    }

    [Fact]
    public void The_next_opening_is_found_over_the_end_of_the_week()
    {
        var area = Create(
            new OpeningHours(DayOfWeek.Sunday, new TimeOnly(9, 0), new TimeOnly(10, 0)),
            new OpeningHours(DayOfWeek.Wednesday, new TimeOnly(7, 0), new TimeOnly(8, 0)));

        area.OpensAfter(_sunday).ShouldBe(_sunday.AddHours(9));
        area.OpensAfter(_sunday.AddHours(9)).ShouldBe(_sunday.AddDays(3).AddHours(7));
        area.OpensAfter(_sunday.AddDays(3).AddHours(8)).ShouldBe(_sunday.AddDays(7).AddHours(9));
    }

    [Fact]
    public void A_smaller_area_has_fewer_square_metres()
    {
        var small = Create(0.01).SquareMetres();
        small.ShouldBe(1_236_000, 5_000);
        Create(0.02).SquareMetres().ShouldBe(small * 4, small * 0.01);
    }

    [Fact]
    public void A_pause_ends_by_itself()
    {
        var now = new DateTimeOffset(_sunday, TimeSpan.Zero);
        var area = Create();
        area.PauseAt(now).ShouldBeNull();
        area.Stop(new AreaPause("Flood", now.AddHours(1)));
        area.PauseAt(now).ShouldNotBeNull();
        area.PauseAt(now.AddHours(1)).ShouldBeNull();
        area.Stop(new AreaPause("Flood", null));
        area.PauseAt(now.AddYears(1)).ShouldNotBeNull();
        area.GoOn();
        area.PauseAt(now).ShouldBeNull();
    }

    [Fact]
    public void An_older_message_about_the_licence_changes_nothing()
    {
        var day = new DateOnly(2027, 1, 10);
        var licence = new KnownLicence(new KnownLicenceId(Guid.CreateVersion7()), "rides");
        licence.AllowsOn(day).ShouldBeFalse();
        licence.Learn(true, day, 2);
        licence.Learn(false, null, 1);
        licence.AllowsOn(day).ShouldBeTrue();
        licence.AllowsOn(day.AddDays(1)).ShouldBeFalse();
        licence.Learn(true, null, 3);
        licence.AllowsOn(day.AddYears(5)).ShouldBeTrue();
    }

    private static RideArea Create(params OpeningHours[] hours) => Create(0.01, hours);

    private static RideArea Create(double size, params OpeningHours[] hours) => new(
        new RideAreaId(Guid.CreateVersion7()),
        new AreaDetails
        {
            Name = "Invented",
            Corners = [new Place(0, 0), new Place(0, size), new Place(size, size), new Place(size, 0)],
            Hours = hours,
        });
}
