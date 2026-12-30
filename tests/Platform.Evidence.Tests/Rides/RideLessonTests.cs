using Platform.Dangers;
using Platform.Evidence.Domain.Rides;

namespace Platform.Evidence.Tests.Rides;

public sealed class RideLessonTests
{
    private const double MetresASecond = 10;

    private static readonly Guid _video = Guid.CreateVersion7();
    private static readonly DateTimeOffset _noon = new(2026, 6, 1, 6, 0, 0, TimeSpan.Zero);
    private static readonly TimeZoneInfo _dhaka = TimeZoneInfo.FindSystemTimeZoneById("Asia/Dhaka");
    private static readonly LessonChoice _all = new(50, 100, 30, 0, 0, _dhaka, []);

    [Fact]
    public void Pictures_are_spread_over_the_way_and_not_over_the_time()
    {
        MomentsOf(Send(_all)).ShouldBe([0, 5000, 10_000, 15_000, 20_000]);
        var standing = Track(20).Select(point => point with { Latitude = 23.7 }).ToArray();
        MomentsOf(Send(_all, points: standing)).ShouldBe([0]);
    }

    [Fact]
    public void Only_filmed_moments_give_pictures()
    {
        MomentsOf(Send(_all, parts: [new RidePart(_video, 4000, 11_000)])).ShouldBe([4000, 9000]);
        Send(_all, parts: []).Lessons.ShouldBeEmpty();
        Send(_all, points: []).Lessons.ShouldBeEmpty();
        Send(null).Lessons.ShouldBeEmpty();
    }

    [Fact]
    public void A_picture_of_a_bump_is_taught_once_and_no_other_picture_shows_the_same_moment()
    {
        var ride = Send(_all, bumps: [Bump(10_400), Bump(10_400)]);
        var ofBumps = ride.Bumps.SelectMany(bump => bump.Pictures).ToArray();

        MomentsOf(ride).ShouldBe([0, 5000, 10_000, 10_000, 15_000, 20_000]);
        ride.Lessons.Where(lesson => lesson.AtMs == 10_000).Select(lesson => lesson.PictureId)
            .ShouldBe(ofBumps.Select(picture => picture.Id), ignoreOrder: true);
        var wanted = ride.ListWanted(_video);
        wanted.Count.ShouldBe(6);
        wanted.Select(picture => picture.Id).ShouldBeUnique();
    }

    [Theory]
    [InlineData(2, new long[] { 10_000, 0 })]
    [InlineData(1, new long[] { 10_000 })]
    [InlineData(3, new long[] { 10_000, 0, 15_000 })]
    public void A_long_ride_keeps_its_bumps_first_and_then_pictures_of_the_whole_way(int most, long[] moments) =>
        MomentsOf(Send(_all with { MostARide = most }, bumps: [Bump(10_400)])).ShouldBe(moments, ignoreOrder: true);

    [Theory]
    [InlineData(18, 6, 12, false)]
    [InlineData(18, 6, 18, true)]
    [InlineData(18, 6, 5, true)]
    [InlineData(18, 6, 6, false)]
    [InlineData(9, 17, 12, true)]
    [InlineData(9, 17, 17, false)]
    [InlineData(5, 5, 12, true)]
    public void Only_the_wanted_local_hours_count(int from, int to, int hour, bool taken)
    {
        var start = _noon.AddHours(hour - 12);
        var ride = Send(_all with { FromHour = from, ToHour = to }, start: start, bumps: [Bump(10_400)]);
        ride.Lessons.Any().ShouldBe(taken);
        ride.Bumps.Single().Pictures.ShouldNotBeEmpty();
    }

    [Theory]
    [InlineData("", 5)]
    [InlineData("23.7 90.4 60", 2)]
    [InlineData(" 23.7  90.4 60 ; 10 10 5;", 2)]
    [InlineData("10 10 500", 0)]
    [InlineData("23.7, 90.4, 60", 0)]
    [InlineData("23.7 90.4", 0)]
    [InlineData("here", 0)]
    [InlineData("123.7 90.4 60", 0)]
    [InlineData("here; 23.7 90.4 60", 2)]
    public void Only_the_wanted_places_count(string places, int pictures) =>
        Send(_all with { Areas = LessonArea.Read(places) }).Lessons.Count.ShouldBe(pictures);

    [Fact]
    public void An_unsure_or_pretended_place_gives_no_picture()
    {
        Send(_all, points: [.. Track(21).Select(point => point with { AccuracyMetres = 31 })]).Lessons.ShouldBeEmpty();
        Send(_all, points: [.. Track(21).Select(point => point with { Pretended = true })], bumps: [Bump(10_400)])
            .Lessons.ShouldBeEmpty();
    }

    private static long[] MomentsOf(Ride ride) => [.. ride.Lessons.Select(lesson => lesson.AtMs)];

    private static FeltBump Bump(long atMs) => new(atMs, MetresASecond, 9, true, []);

    private static TrackPoint[] Track(int seconds) => [.. Enumerable.Range(0, seconds).Select(second => new TrackPoint(
        second * 1000, 23.7 + (second * (MetresASecond + 0.001) / Place.MetresPerDegree), 90.4, 5, MetresASecond, 0, false))];

    private static Ride Send(
        LessonChoice? choice,
        RidePart[]? parts = null,
        TrackPoint[]? points = null,
        FeltBump[]? bumps = null,
        DateTimeOffset? start = null)
    {
        var from = start ?? _noon;
        var filmed = new FilmedRide(
            from, from.AddSeconds(30), parts ?? [new RidePart(_video, 0, 30_000)], points ?? Track(21), bumps ?? []);
        return new Ride(
            new RideId(Guid.CreateVersion7()), Guid.CreateVersion7(), filmed,
            new PicturePlan(1, 4, 3000, choice), Guid.CreateVersion7, TimeSpan.Zero, from);
    }
}
