using Microsoft.Extensions.DependencyInjection;
using Platform.Dangers;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Training;
using Platform.Evidence.Domain.Training;
using Platform.Evidence.Tests.Running;

namespace Platform.Evidence.Tests.Training;

public sealed class RoadSquareTests(Containers containers)
{
    private const double MetreOfLatitude = 1 / Place.MetresPerDegree;

    private static readonly RoadGrid _grid = new(SquareMetres: 500, BorderMetres: 30);
    private static readonly SideShares _shares = new(HiddenPercent: 20, TuningPercent: 15);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void A_place_in_the_middle_lies_in_one_square_and_a_place_at_a_corner_near_four()
    {
        var corner = new Place(5300 * 500 * MetreOfLatitude, 0);
        var middle = new Place(corner.Latitude + (250 * MetreOfLatitude), 250 * MetreOfLatitude);

        _grid.SquaresNear(middle).ShouldBe(["5300:0"]);
        _grid.SquaresNear(corner).ShouldBe(["5299:-1", "5299:0", "5300:-1", "5300:0"]);
    }

    [Fact]
    public void Two_places_of_one_hole_never_get_two_sides()
    {
        var random = new Random(7);

        for (var turn = 0; turn < 5000; turn++)
        {
            var first = new Place(23.7 + (random.NextDouble() * 0.2), 90.3 + (random.NextDouble() * 0.2));
            var second = new Place(
                first.Latitude + (random.Next(-20, 21) * MetreOfLatitude), first.Longitude + (random.Next(-20, 21) * MetreOfLatitude));
            RoadSide[] sides = [SideOf(first), SideOf(second)];

            sides.Where(side => side != RoadSide.Border).Distinct().Count().ShouldBeLessThanOrEqualTo(1);
        }
    }

    [Fact]
    public void The_shares_are_met_and_a_square_always_gets_the_same_side()
    {
        var sides = Enumerable.Range(0, 10_000).Select(number => RoadSquare.Choose($"{number}:7", _shares).Side).ToArray();

        sides.Count(side => side == RoadSide.Hidden).ShouldBeInRange(1850, 2150);
        sides.Count(side => side == RoadSide.Tuning).ShouldBeInRange(1350, 1650);
        Enumerable.Range(0, 100).Select(number => RoadSquare.Choose($"{number}:7", _shares).Side).ShouldBe(sides.Take(100));
    }

    [Fact]
    public async Task A_changed_share_changes_no_square_that_is_in_use()
    {
        await using var app = new EvidenceApp(containers);
        app.SignIn(out var account, Permissions.MarkPictures).Dispose();
        var places = Enumerable.Range(0, 25).Select(number => new Place(23.7 + (number * 0.0045), 90.39)).ToArray();
        var before = await ReadSidesAsync(app, account, places);
        before.Distinct().Count().ShouldBeGreaterThan(1);

        await app.SetAsync(EvidenceSettings.HiddenPercent, "40");
        await app.SetAsync(EvidenceSettings.TuningPercent, "40");

        (await ReadSidesAsync(app, account, places)).ShouldBe(before);
    }

    private static RoadSide SideOf(Place place) =>
        RoadSquare.SideOf([.. _grid.SquaresNear(place).Select(key => RoadSquare.Choose(key, _shares))]);

    private static async Task<IReadOnlyList<RoadSide>> ReadSidesAsync(EvidenceApp app, Guid account, IEnumerable<Place> places)
    {
        List<RoadSide> sides = [];

        foreach (var place in places)
        {
            var id = new TrainingPictureId(await app.AddPictureAsync(account, place));
            sides.Add(await app.UseAsync(async services =>
                (await services.GetRequiredService<ITrainingStore>().FindAsync(id, Token))!.Side));
        }

        return sides;
    }
}
