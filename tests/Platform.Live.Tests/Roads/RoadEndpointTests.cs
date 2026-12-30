using System.Net;
using System.Net.Http.Json;
using Platform.Application;
using Platform.Dangers;
using Platform.Live.Application.Access;
using Platform.Live.Application.HoleMap;
using Platform.Live.Application.Roads;
using Platform.Live.Domain.Dangers;
using Platform.Live.Domain.Roads;
using Platform.Live.Tests.Running;
using Platform.Testing;
using static Platform.Live.Tests.Roads.RoadSamples;

namespace Platform.Live.Tests.Roads;

public sealed class RoadEndpointTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_learned_line_reaches_phones_and_a_removed_one_leaves_them()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInRoadTeam();
        using var phone = app.CreateClient();

        (await team.LearnAsync(Ride(North(), RoadKind.ServiceLane))).NewLines.ShouldBe(1);
        (await team.LearnAsync(Ride(North(), RoadKind.ServiceLane))).BetterLines.ShouldBe(1);

        var line = (await team.ReadLinesAsync()).ShouldHaveSingleItem();
        line.Rides.ShouldBe(2);
        var road = (await ReadCellsAsync(phone)).SelectMany(cell => cell.Roads).ShouldHaveSingleItem();
        (road.Id, road.Road, road.Points.Count).ShouldBe((line.Id, RoadKind.ServiceLane, line.Points.Count));

        (await RemoveAsync(team, line.Id, line.Version - 1)).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
        (await RemoveAsync(team, line.Id, line.Version)).ShouldBeEmpty();
        (await RemoveAsync(team, line.Id, line.Version)).ShouldBe([RoadErrorCodes.Unknown]);
        (await RemoveAsync(team, Guid.Empty, 1)).ShouldBe([RoadErrorCodes.Unknown]);
        (await ReadCellsAsync(phone)).ShouldBeEmpty();
    }

    [Fact]
    public async Task The_same_ride_sent_twice_counts_once_and_nobody_else_can_use_its_number()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInRoadTeam();
        using var other = app.SignInRoadTeam();
        var id = Guid.CreateVersion7();

        var first = await (await team.TryLearnAsync(id, Ride(North()))).ReadAsync<RoadRideView>();
        var again = await (await team.TryLearnAsync(id, Ride(North()))).ReadAsync<RoadRideView>();

        again.ShouldBe(first);
        (await team.ReadLinesAsync()).Single().Rides.ShouldBe(1);
        (await (await other.TryLearnAsync(id, Ride(North()))).ReadCodesAsync()).ShouldBe([RoadErrorCodes.AlreadyThere]);
    }

    [Fact]
    public async Task The_lane_is_measured_before_a_ride_teaches_and_all_rides_are_added_up()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInRoadTeam();
        var ride = Ride(North(), accuracy: 0.5) with { Kept = new KeptLane(3, 2) };
        (await ReadScoreAsync(team)).ShouldBe(LaneScore.Nothing);

        (await team.LearnAsync(ride)).Lane.ShouldBe(LaneScore.Nothing);
        var second = await team.LearnAsync(ride);
        var third = await team.LearnAsync(ride);

        second.Lane.ShouldBe(new LaneScore(0, 0, 51, 0));
        third.Lane.UnsureRight.ShouldBe(51);
        (await ReadScoreAsync(team)).ShouldBe(new LaneScore(0, 0, 102, 0));
    }

    private static async Task<LaneScore> ReadScoreAsync(HttpClient team) =>
        await (await team.GetAsync($"{Lines}/lane-score", Token)).ReadAsync<LaneScore>();

    [Fact]
    public async Task Wrong_rides_are_refused_with_a_reason()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInRoadTeam();
        var tooMany = Ride(Enumerable.Repeat(Start, 8001));

        (await CodesOfAsync(Ride(North(20)))).ShouldBe([RoadErrorCodes.NothingLearned]);
        (await CodesOfAsync()).ShouldBe([RequestErrorCodes.Required]);
        (await CodesOfAsync(new RidePart(RoadKind.Main, RoadHeight.Ground, null!))).ShouldBe([RequestErrorCodes.Required]);
        (await CodesOfAsync(Ride(North(), (RoadKind)9))).ShouldBe([RequestErrorCodes.WrongFormat]);
        (await CodesOfAsync(Ride(North()) with { Kept = new KeptLane(2, 3) })).ShouldBe([RoadErrorCodes.WrongLane]);
        (await CodesOfAsync(tooMany)).ShouldBe([RequestErrorCodes.OutOfRange]);
        (await CodesOfAsync([.. Enumerable.Repeat(Ride(North()), 51)])).ShouldBe([RequestErrorCodes.OutOfRange]);
        (await (await team.TryLearnAsync(Guid.Empty, Ride(North()))).ReadCodesAsync()).ShouldBe([RequestErrorCodes.Required]);

        async Task<string[]> CodesOfAsync(params RidePart[] parts) =>
            [.. await (await team.TryLearnAsync(Guid.CreateVersion7(), parts)).ReadCodesAsync()];
    }

    [Fact]
    public async Task Only_people_with_the_right_teach_or_remove_roads()
    {
        await using var app = new LiveApp(containers);
        using var viewer = app.SignIn(Permissions.ViewDangers, Permissions.ChangeDangers);
        using var guest = app.CreateClient();

        (await viewer.TryLearnAsync(Guid.CreateVersion7(), Ride(North()))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await viewer.PostAsJsonAsync($"{Lines}/remove", new RemoveRoadLine(Guid.CreateVersion7(), 1, null), Token))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await viewer.ReadLinesAsync()).ShouldBeEmpty();
        (await guest.GetAsync(Lines, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_name_reaches_phones_stays_when_the_road_is_learned_again_and_can_be_taken_away()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInRoadTeam();
        using var viewer = app.SignIn(Permissions.ViewDangers);
        using var phone = app.CreateClient();
        await team.LearnAsync(Ride(North()));
        var line = (await team.ReadLinesAsync()).Single();
        line.Name.ShouldBeNull();

        (await NameAsync(viewer, line, "Invented Road")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await (await NameAsync(team, line, new string('a', 81))).ReadCodesAsync()).ShouldBe([RequestErrorCodes.TooLong]);
        (await (await NameAsync(team, line with { Version = 9 }, "a")).ReadCodesAsync()).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
        (await (await NameAsync(team, line with { Id = Guid.CreateVersion7() }, "a")).ReadCodesAsync()).ShouldBe([RoadErrorCodes.Unknown]);
        (await NameAsync(team, line, " Invented Road ")).EnsureSuccessStatusCode();
        await team.LearnAsync(Ride(North()));

        line = (await team.ReadLinesAsync()).Single();
        line.Name.ShouldBe("Invented Road");
        (await ReadCellsAsync(phone)).SelectMany(cell => cell.Roads).Single().Name.ShouldBe("Invented Road");
        (await (await NameAsync(team, line, " ")).ReadAsync<RoadLineView>()).Name.ShouldBeNull();
    }

    [Fact]
    public async Task A_landmark_reaches_phones_moves_and_leaves_them()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInRoadTeam();
        using var viewer = app.SignIn(Permissions.ViewDangers);
        using var phone = app.CreateClient();
        var landmark = new SaveLandmark(Guid.CreateVersion7(), " Invented Tower ", Start.Latitude, Start.Longitude, 0, "Test");

        (await SaveAsync(viewer, landmark)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SaveAsync(team, landmark)).EnsureSuccessStatusCode();
        (await (await SaveAsync(team, landmark)).ReadCodesAsync()).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
        var shown = (await ReadCellsAsync(phone)).SelectMany(cell => cell.Landmarks).ShouldHaveSingleItem();
        (shown.Name, shown.Latitude).ShouldBe(("Invented Tower", Start.Latitude));

        (await SaveAsync(team, landmark with { Latitude = Start.Latitude + 0.001, Version = 1 })).EnsureSuccessStatusCode();
        var known = (await (await viewer.GetAsync(Landmarks, Token)).ReadAsync<LandmarkView[]>()).ShouldHaveSingleItem();
        (known.Latitude, known.Version).ShouldBe((Start.Latitude + 0.001, 2));

        (await RemoveAsync(1)).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
        (await RemoveAsync(2)).ShouldBeEmpty();
        (await RemoveAsync(2)).ShouldBe([RoadErrorCodes.UnknownLandmark]);
        (await ReadCellsAsync(phone)).ShouldBeEmpty();

        async Task<string[]> RemoveAsync(int version)
        {
            using var answer = await team.PostAsJsonAsync(
                $"{Landmarks}/remove", new RemoveLandmark(landmark.Id, version, "Test"), Token);
            return answer.IsSuccessStatusCode ? [] : [.. await answer.ReadCodesAsync()];
        }
    }

    [Fact]
    public async Task A_wrong_landmark_is_refused_with_a_reason()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInRoadTeam();
        var good = new SaveLandmark(Guid.CreateVersion7(), "Invented Tower", Start.Latitude, Start.Longitude, 0, "Test");

        (await CodesOfAsync(good with { Id = Guid.Empty })).ShouldBe([RequestErrorCodes.Required]);
        (await CodesOfAsync(good with { Name = " " })).ShouldBe([RequestErrorCodes.Required]);
        (await CodesOfAsync(good with { Name = new string('a', 81) })).ShouldBe([RequestErrorCodes.TooLong]);
        (await CodesOfAsync(good with { Latitude = null })).ShouldBe([RequestErrorCodes.Required]);
        (await CodesOfAsync(good with { Longitude = null })).ShouldBe([RequestErrorCodes.Required]);
        (await CodesOfAsync(good with { Latitude = 1 })).ShouldBe([RoadErrorCodes.LandmarkOutside]);
        (await CodesOfAsync(good with { Latitude = 400 })).ShouldBe([RoadErrorCodes.LandmarkOutside]);

        async Task<string[]> CodesOfAsync(SaveLandmark landmark) => [.. await (await SaveAsync(team, landmark)).ReadCodesAsync()];
    }

    private static Task<HttpResponseMessage> SaveAsync(HttpClient team, SaveLandmark landmark) =>
        team.PutAsJsonAsync(Landmarks, landmark, Token);

    private static Task<HttpResponseMessage> NameAsync(HttpClient team, RoadLineView line, string name) =>
        team.PostAsJsonAsync($"{Lines}/name", new NameRoadLine(line.Id, line.Version, name, "Test"), Token);

    private static async Task<string[]> RemoveAsync(HttpClient team, Guid id, int version)
    {
        using var answer = await team.PostAsJsonAsync($"{Lines}/remove", new RemoveRoadLine(id, version, "Test"), Token);
        return answer.IsSuccessStatusCode ? [] : [.. await answer.ReadCodesAsync()];
    }

    private static async Task<MapCellCopy[]> ReadCellsAsync(HttpClient phone)
    {
        var index = await (await phone.GetAsync("/hole-map", Token)).ReadAsync<HoleMapIndex>();
        return index.Cells.Count == 0
            ? []
            : await (await phone.GetAsync($"/hole-map/cells?keys={string.Join(',', index.Cells.Select(cell => cell.Key))}", Token))
                .ReadAsync<MapCellCopy[]>();
    }
}
