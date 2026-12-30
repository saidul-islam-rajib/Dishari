using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.AccountsDecisions.Contracts.Events;
using Platform.Application;
using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Live.Application;
using Platform.Live.Application.Access;
using Platform.Live.Application.Dangers;
using Platform.Live.Application.DangerTypes;
using Platform.Live.Domain.Dangers;
using Platform.Live.Domain.DangerTypes;
using Platform.Live.Tests.Running;
using Platform.Settings;
using Platform.Testing;

namespace Platform.Live.Tests.Dangers;

public sealed class DangerEndpointTests(LiveApp app) : IClassFixture<LiveApp>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_hole_of_the_team_is_live_at_once_and_not_visited()
    {
        using var team = app.SignInTeam();
        var added = await team.AddAsync(DangerSamples.Hole());
        var read = await team.ReadDangerAsync(added.Id);

        read.Warns.ShouldBeTrue();
        read.State.ShouldBe(DangerState.Active);
        read.Confirmation.ShouldBe(DangerConfirmation.NotVisited);
        read.EndsAt.ShouldBeNull();
        read.Version.ShouldBe(1);
    }

    [Fact]
    public async Task Nobody_can_claim_a_visit_from_the_dashboard()
    {
        using var team = app.SignInTeam();
        var answer = await team.PostAsJsonAsync(
            DangerSamples.Path,
            new
            {
                Id = Guid.CreateVersion7(),
                Danger = DangerSamples.Hole(),
                Reason = "Test",
                Confirmation = "Visited",
            },
            Responses.Format,
            Token);

        (await answer.ReadCodesAsync()).ShouldBe([RequestErrorCodes.Malformed]);
    }

    [Fact]
    public async Task The_same_request_twice_adds_one_danger()
    {
        using var team = app.SignInTeam();
        using var other = app.SignInTeam();
        var id = Guid.CreateVersion7();
        var hole = DangerSamples.Hole(23.71, 90.41);

        await (await team.TryAddAsync(hole, id)).ReadAsync<DangerView>();
        (await (await team.TryAddAsync(hole, id)).ReadAsync<DangerView>()).Version.ShouldBe(1);
        (await (await team.TryAddAsync(hole with { Direction = 1 }, id)).ReadCodesAsync()).ShouldBe([DangerErrorCodes.AlreadyThere]);
        (await (await other.TryAddAsync(hole, id)).ReadCodesAsync()).ShouldBe([DangerErrorCodes.AlreadyThere]);
    }

    [Fact]
    public async Task The_same_request_at_the_same_moment_adds_one_danger()
    {
        using var team = app.SignInTeam();
        var id = Guid.CreateVersion7();
        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => team.TryAddAsync(DangerSamples.Hole(), id)));

        answers.ShouldAllBe(answer => answer.IsSuccessStatusCode || answer.StatusCode == HttpStatusCode.Conflict);
        answers.ShouldContain(answer => answer.IsSuccessStatusCode);
        (await team.ReadDangerAsync(id)).Version.ShouldBe(1);
    }

    [Fact]
    public async Task Two_people_who_edit_the_same_hole_never_overwrite_each_other()
    {
        using var team = app.SignInTeam();
        var hole = await team.AddAsync(DangerSamples.Hole());

        var answers = await Task.WhenAll(Enumerable.Range(1, 4)
            .Select(direction => team.ChangeAsync(hole, DangerSamples.Hole() with { Direction = direction })));

        answers.Count(answer => answer.IsSuccessStatusCode).ShouldBe(1);
        answers.Count(answer => answer.StatusCode == HttpStatusCode.Conflict).ShouldBe(3);
        (await team.ReadDangerAsync(hole.Id)).Version.ShouldBe(2);
        (await (await team.ChangeAsync(hole, DangerSamples.Hole())).ReadCodesAsync()).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
    }

    [Fact]
    public async Task A_place_outside_dhaka_or_an_incomplete_danger_is_refused()
    {
        using var team = app.SignInTeam();

        (await (await team.TryAddAsync(DangerSamples.Hole(22.35, 91.78))).ReadCodesAsync()).ShouldBe([DangerErrorCodes.OutsideArea]);
        (await (await team.TryAddAsync(DangerSamples.Other("ufo"))).ReadCodesAsync()).ShouldBe([DangerTypeErrorCodes.Unknown]);
        (await (await team.TryAddAsync(new DangerInput())).ReadCodesAsync())
            .ShouldBe([RequestErrorCodes.Required, RequestErrorCodes.Required]);
        (await (await team.TryAddAsync(DangerSamples.Hole() with { Place = new PlaceInput(null, 90) })).ReadCodesAsync())
            .ShouldBe([RequestErrorCodes.Required]);
        (await (await team.TryAddAsync(DangerSamples.Hole() with { Road = (RoadKind)99 })).ReadCodesAsync())
            .ShouldBe([RequestErrorCodes.WrongFormat]);
        (await (await team.TryAddAsync(DangerSamples.Hole(), Guid.Empty)).ReadCodesAsync()).ShouldBe([RequestErrorCodes.Required]);
        (await (await team.PostAsJsonAsync(DangerSamples.Path, new { Id = Guid.CreateVersion7(), Reason = "Test" }, Token))
            .ReadCodesAsync()).ShouldBe([RequestErrorCodes.Required]);
    }

    [Fact]
    public async Task A_change_is_checked_like_a_new_danger_and_must_change_something()
    {
        using var team = app.SignInTeam();
        var hole = await team.AddAsync(DangerSamples.Hole());

        (await (await team.ChangeAsync(hole, DangerSamples.Hole())).ReadCodesAsync()).ShouldBe([DangerErrorCodes.Unchanged]);
        (await (await team.ChangeAsync(hole, DangerSamples.Hole(0, 0))).ReadCodesAsync()).ShouldBe([DangerErrorCodes.OutsideArea]);
        (await (await team.ChangeAsync(hole with { Id = Guid.NewGuid() }, DangerSamples.Hole())).ReadCodesAsync())
            .ShouldBe([DangerErrorCodes.Unknown]);
        (await (await team.ChangeAsync(hole with { Id = Guid.Empty }, DangerSamples.Hole())).ReadCodesAsync())
            .ShouldBe([DangerErrorCodes.Unknown]);

        var moved = await (await team.ChangeAsync(hole, DangerSamples.Hole(23.781, 90.401))).ReadAsync<DangerView>();
        moved.Details.Place.ShouldBe(new Place(23.781, 90.401));
        moved.Version.ShouldBe(2);
    }

    [Fact]
    public async Task A_new_serious_depth_changes_which_saved_holes_warn()
    {
        await using var own = new LiveApp(app.Containers);
        using var team = own.SignInTeam();
        var shallow = await team.AddAsync(DangerSamples.Hole(depth: 4));
        shallow.Warns.ShouldBeFalse();
        shallow.Level.ShouldBe(DangerLevel.Ignorable);

        await own.UseAsync(async services =>
        {
            await services.GetRequiredService<IKnownSettings>().KeepAsync(
                new SettingValueChanged("live", LiveSettings.SeriousDepthCm, "4", 2), Token);
            return true;
        });

        (await team.ReadDangerAsync(shallow.Id)).Warns.ShouldBeTrue();
    }

    [Fact]
    public async Task A_type_that_is_switched_off_stops_its_dangers_and_keeps_them()
    {
        await using var own = new LiveApp(app.Containers);
        using var team = own.SignIn(Permissions.ViewDangers, Permissions.ChangeDangers, Permissions.ChangeDangerTypes);
        var breaker = await team.AddAsync(DangerSamples.Other("speed_breaker"));
        breaker.Warns.ShouldBeTrue();

        await (await team.PutAsJsonAsync(
            "/admin/danger-types", new ChangeDangerType("speed_breaker", false, null, null, 0, "Test"), Token))
            .ReadAsync<DangerTypeForTeam>();

        var kept = await team.ReadDangerAsync(breaker.Id);
        kept.Warns.ShouldBeFalse();
        kept.State.ShouldBe(DangerState.Active);
    }

    [Fact]
    public async Task The_list_comes_in_pages_newest_first_and_by_type_and_place()
    {
        await using var own = new LiveApp(app.Containers);
        using var team = own.SignInTeam();
        var added = new List<Guid>();

        for (var index = 0; index < 5; index++)
        {
            added.Add((await team.AddAsync(DangerSamples.Hole(23.75 + (index * 0.01)))).Id);
        }

        var crossing = await team.AddAsync(DangerSamples.Other("rail_crossing"));
        added.Reverse();

        var first = await ReadPageAsync(team, "?type=pothole&size=3");
        first.HasMore.ShouldBeTrue();
        var second = await ReadPageAsync(team, $"?type=pothole&size=3&after={first.Items[^1].Id}");
        second.HasMore.ShouldBeFalse();
        first.Items.Concat(second.Items).Select(danger => danger.Id).ShouldBe(added);

        (await ReadPageAsync(team, "?type=rail_crossing")).Items.ShouldHaveSingleItem().Id.ShouldBe(crossing.Id);
        (await ReadPageAsync(team, "?type=pothole&south=23.755&west=90&north=23.775&east=91")).Items.Count.ShouldBe(2);
        (await ReadPageAsync(team, "?state=Repaired")).Items.ShouldBeEmpty();
        (await team.GetAsync($"{DangerSamples.Path}?north=23", Token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await team.GetAsync($"{DangerSamples.Path}?size=101", Token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Every_point_of_the_map_comes_at_once()
    {
        await using var own = new LiveApp(app.Containers);
        using var team = own.SignInTeam();
        var hole = await team.AddAsync(DangerSamples.Hole());
        var shallow = await team.AddAsync(DangerSamples.Hole(depth: 1));
        var block = await team.AddAsync(DangerSamples.Other("road_block"));

        (await ReadPointsAsync("")).Select(point => (point.Id, point.Warns, point.Version))
            .ShouldBe([(block.Id, true, 1), (shallow.Id, false, 1), (hole.Id, true, 1)]);
        (await ReadPointsAsync("?type=pothole")).Length.ShouldBe(2);
        own.Clock.Move(TimeSpan.FromHours(2));
        (await ReadPointsAsync("?ended=true")).ShouldHaveSingleItem().Id.ShouldBe(block.Id);
        (await ReadPointsAsync("?state=Removed")).ShouldBeEmpty();

        async Task<DangerPoint[]> ReadPointsAsync(string query) =>
            await (await team.GetAsync($"{DangerSamples.Path}/points{query}", Token)).ReadAsync<DangerPoint[]>();
    }

    [Fact]
    public async Task Only_people_with_the_right_see_and_change_dangers()
    {
        using var guest = app.CreateClient();
        using var viewer = app.SignIn(Permissions.ViewDangers);
        using var nobody = app.SignIn();

        (await guest.GetAsync(DangerSamples.Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await nobody.GetAsync(DangerSamples.Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await viewer.GetAsync(DangerSamples.Path, Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await viewer.TryAddAsync(DangerSamples.Hole())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await viewer.GetAsync($"{DangerSamples.Path}/{Guid.NewGuid()}", Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await viewer.GetAsync($"{DangerSamples.Path}/{Guid.Empty}", Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static async Task<Page<DangerView>> ReadPageAsync(HttpClient team, string query) =>
        await (await team.GetAsync($"{DangerSamples.Path}{query}", Token)).ReadAsync<Page<DangerView>>();
}
