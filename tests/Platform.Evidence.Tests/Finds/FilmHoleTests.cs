using Platform.Evidence.Domain.Finds;

namespace Platform.Evidence.Tests.Finds;

public sealed class FilmHoleTests
{
    [Fact]
    public void Each_hole_is_counted_once()
    {
        var ride = new DrawnRide();
        DrawnHole[] holes = [new(60, 0.3), new(95, -0.8), new(140, 1)];

        ride.Find(holes).Count.ShouldBe(3);
        ride.Find().ShouldBeEmpty();
    }

    [Fact]
    public void A_shadow_in_one_or_two_pictures_is_no_hole()
    {
        var ride = new DrawnRide();
        var shadow = new SeenFind("pothole", 0.99, new SeenBox(0.4, 0.7, 0.1, 0.05));
        var film = ride.Film([new DrawnHole(60, 0)], (atMs, finds) => atMs is 12_000 or 12_250 ? [.. finds, shadow] : finds);

        ride.Find(film).ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData(11)]
    [InlineData(3)]
    [InlineData(1.5)]
    public void Something_that_moves_with_the_bike_is_no_hole(double speed)
    {
        var ride = new DrawnRide { Speed = speed };
        var own = new SeenFind("pothole", 0.99, new SeenBox(0.4, 0.8, 0.1, 0.05));

        ride.Find(ride.Film([], (_, _) => [own])).ShouldBeEmpty();
    }

    [Fact]
    public void A_hole_that_is_lost_for_a_moment_stays_one_hole()
    {
        var ride = new DrawnRide { Speed = 6 };
        var film = ride.Film([new DrawnHole(60, 0)], (atMs, finds) => atMs is 8750 or 9000 ? [] : finds);

        film.Looks.Count(look => look.Finds.Count > 0).ShouldBeGreaterThan(5);
        ride.Find(film).ShouldHaveSingleItem();
    }

    [Fact]
    public void Two_holes_side_by_side_stay_two()
    {
        var found = new DrawnRide().Find(new DrawnHole(60, -0.8), new DrawnHole(60, 0.9, Type: "open_manhole"));

        found.Select(hole => hole.Type).Order().ShouldBe(["open_manhole", "pothole"]);
        found.Single(hole => hole.Type == "pothole").Point.Longitude
            .ShouldBeLessThan(found.Single(hole => hole.Type == "open_manhole").Point.Longitude);
    }

    [Fact]
    public void Two_holes_right_behind_each_other_stay_two() =>
        new DrawnRide().Find(new DrawnHole(60, 0), new DrawnHole(64, 0)).Count.ShouldBe(2);

    [Fact]
    public void Standing_still_in_front_of_a_hole_counts_it_once()
    {
        var ride = new DrawnRide { Stands = (6, 12) };

        ride.Find(new DrawnHole(62, 0)).ShouldHaveSingleItem();
    }

    [Fact]
    public void A_find_that_is_only_seen_while_standing_is_no_hole()
    {
        var ride = new DrawnRide { Stands = (5, 12) };
        var shadow = new SeenFind("pothole", 0.99, new SeenBox(0.4, 0.7, 0.1, 0.05));

        ride.Find(ride.Film([], (atMs, _) => atMs is > 5000 and < 12_000 ? [shadow] : [])).ShouldBeEmpty();
    }

    [Fact]
    public void Two_names_for_the_same_spot_give_the_surer_one()
    {
        var ride = new DrawnRide();
        var film = ride.Film([new DrawnHole(60, 0)], (_, finds) =>
            [.. finds.SelectMany(find => new[] { find, find with { Type = "water", Certainty = 0.7 } })]);
        var hole = ride.Find(film).ShouldHaveSingleItem();

        hole.Type.ShouldBe("pothole");
        hole.Certainty.ShouldBe(0.9, 1e-9);
    }

    [Fact]
    public void Pictures_without_a_known_place_are_left_out()
    {
        var ride = new DrawnRide();
        var film = ride.Film(new DrawnHole(60, 0));
        var rules = new FilmHoles(DrawnRide.Rules, DrawnRide.LongestGapMs);

        rules.Find(film, [.. ride.Points().Where(point => point.AtMs is < 2000 or > 8000)]).ShouldBeEmpty();
        rules.Find(film, []).ShouldBeEmpty();
        rules.Find(film with { Looks = [.. film.Looks.Select(look => look with { AtMs = look.AtMs + 60_000 })] }, ride.Points())
            .ShouldBeEmpty();
    }

    [Fact]
    public void Finds_above_the_road_are_left_out()
    {
        var ride = new DrawnRide();
        var sky = new SeenFind("pothole", 0.99, new SeenBox(0.4, 0.05, 0.1, 0.05));

        ride.Find(ride.Film([], (_, _) => [sky])).ShouldBeEmpty();
    }
}
