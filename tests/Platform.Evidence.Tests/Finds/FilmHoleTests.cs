using Platform.Dangers;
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

    public static TheoryData<string, object> Rides { get; } = new()
    {
        { "usual", new DrawnRide() },
        { "low and steep", new DrawnRide { Height = 0.8, Tilt = 20 } },
        { "high", new DrawnRide { Height = 1.5, Tilt = 15 } },
        { "upright phone", new DrawnRide { FilmWidth = 1080, FilmHeight = 1920, Tilt = 5 } },
        { "looks back", new DrawnRide { LooksBack = true } },
        { "turned aside", new DrawnRide { Turned = 6 } },
        { "bend to the right", new DrawnRide { BendRadius = 60 } },
        { "bend to the left", new DrawnRide { BendRadius = -60 } },
        { "over a hill", new DrawnRide { Slope = metres => 3 * Math.Sin(metres / 25) } },
        { "slow", new DrawnRide { Speed = 4, Seconds = 45 } },
        { "60 km/h", new DrawnRide { Speed = 16.7, Seconds = 14, SeesMetres = 20 } },
        { "wide lens", new DrawnRide { LongSideDegrees = 75 } },
        { "no speed known", new DrawnRide { KnowsSpeed = false } },
    };

    [Theory]
    [MemberData(nameof(Rides))]
    public void The_place_is_nearer_than_the_simple_way(string name, object drawn)
    {
        var ride = (DrawnRide)drawn;
        DrawnHole[] holes = [new(50, 0.4), new(80, -0.9), new(110, 1.2), new(140, 0)];
        var (ours, simple, wide) = (0d, 0d, 0d);
        var rounds = 10;

        for (var seed = 0; seed < rounds; seed++)
        {
            var shaken = ride with { Seed = seed, BoxFault = 0.002, GpsMetres = ride.KnowsSpeed ? 1 : 0.5 };
            var found = shaken.Find(holes);
            found.Count.ShouldBe(holes.Length, name);

            foreach (var hole in holes)
            {
                var near = found.MinBy(other => new Place(other.Point.Latitude, other.Point.Longitude).MetresTo(ride.TruePlace(hole)))!;
                var clear = near.Sightings.MinBy(sighting => Math.Abs(Math.Abs(sighting.Spot.Ahead) - 6))!;
                ours += new Place(near.Point.Latitude, near.Point.Longitude).MetresTo(ride.TruePlace(hole));
                simple += ride.PlaceAt(clear.AtMs / 1000d).MetresTo(ride.TruePlace(hole));
                wide += Math.Abs(near.WidthMetres - hole.Width);
            }
        }

        var count = rounds * holes.Length;
        TestContext.Current.TestOutputHelper!.WriteLine($"{name}: {ours / count:F2} m, simple {simple / count:F2} m, width {wide / count:F2} m");
        (ours / count).ShouldBeLessThan(simple / count / 2);
        (ours / count).ShouldBeLessThan(2.5);
        (wide / count).ShouldBeLessThan(0.3);
    }

    [Fact]
    public void A_poor_gps_costs_no_more_than_the_simple_way()
    {
        var ride = new DrawnRide { GpsMetres = 8, BoxFault = 0.002 };
        var hole = new DrawnHole(100, 0.5);
        var (ours, simple) = (0d, 0d);

        for (var seed = 0; seed < 40; seed++)
        {
            var shaken = ride with { Seed = seed };
            var found = shaken.Find(hole).ShouldHaveSingleItem();
            var line = new RideLine(shaken.Points(), DrawnRide.LongestGapMs, DrawnRide.Rules.DirectionMetres);
            var clear = found.Sightings.MinBy(sighting => Math.Abs(sighting.Spot.Ahead - 6))!;
            var stood = line.PointAt(clear.Passed);
            found.Point.AccuracyMetres.ShouldBe(8);
            ours += new Place(found.Point.Latitude, found.Point.Longitude).MetresTo(ride.TruePlace(hole));
            simple += new Place(stood.Latitude, stood.Longitude).MetresTo(ride.TruePlace(hole));
        }

        ours.ShouldBeLessThan(simple);
    }

    [Fact]
    public void A_hole_at_the_edge_of_the_picture_is_placed_by_its_whole_views()
    {
        var ride = new DrawnRide { FilmWidth = 1080, FilmHeight = 1920 };
        var hole = new DrawnHole(60.6, 1.2);
        var found = ride.Find(hole).ShouldHaveSingleItem();

        found.Sightings.ShouldContain(sighting => sighting.Box.IsCut(DrawnRide.Rules.EdgeShare));
        new Place(found.Point.Latitude, found.Point.Longitude).MetresTo(ride.TruePlace(hole)).ShouldBeLessThan(0.6);
        found.WidthMetres.ShouldBe(hole.Width, 0.1);
    }

    [Fact]
    public void A_hole_after_the_last_place_is_put_straight_ahead()
    {
        var ride = new DrawnRide { Seconds = 6, SeesMetres = 12 };
        var hole = new DrawnHole(69, 0.5);
        var found = ride.Find(ride.Film(hole)).ShouldHaveSingleItem();

        new Place(found.Point.Latitude, found.Point.Longitude).MetresTo(ride.TruePlace(hole)).ShouldBeLessThan(1);
    }
}
