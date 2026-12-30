using System.Net;
using System.Net.Http.Json;
using Platform.Application;
using Platform.Dangers;
using Platform.Live.Application.Access;
using Platform.Live.Application.RoadLetters;
using Platform.Live.Application.Roads;
using Platform.Live.Domain.RoadLetters;
using Platform.Live.Domain.Roads;
using Platform.Live.Tests.Dangers;
using Platform.Live.Tests.Roads;
using Platform.Live.Tests.Running;
using Platform.Testing;
using static Platform.Live.Tests.Dangers.DangerSamples;
using static Platform.Live.Tests.Roads.RoadSamples;

namespace Platform.Live.Tests.RoadLetters;

public sealed class RoadLetterTests(Containers containers)
{
    private const string Letters = "/admin/road-letters";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Serious_holes_come_with_the_name_of_their_road_and_their_last_letter()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInRoadTeam();
        await team.LearnAsync(Ride(North()));
        var line = (await team.ReadLinesAsync()).Single();
        (await team.PostAsJsonAsync($"{Lines}/name", new NameRoadLine(line.Id, line.Version, "Invented Road", "Test"), Token))
            .EnsureSuccessStatusCode();
        var near = Start.Move(3, 200);
        var far = Start.Move(400, 200);
        var named = await team.AddAsync(Hole(near.Latitude, near.Longitude));
        var unnamed = await team.AddAsync(Hole(far.Latitude, far.Longitude));
        var raised = await team.AddAsync(Hole(near.Latitude, near.Longitude) with { Height = RoadHeight.Raised });
        await team.AddAsync(Hole(far.Latitude, far.Longitude + 0.01, 1));
        var repaired = await team.AddAsync(Hole(far.Latitude + 0.01, far.Longitude));
        (await team.RepairAsync(repaired)).EnsureSuccessStatusCode();
        await team.AddAsync(Other("road_block"));

        await SendAsync(team, new(Guid.CreateVersion7(), "First office", [named.Id], "Test"));
        app.Clock.Move(TimeSpan.FromMinutes(1));
        await SendAsync(team, new(Guid.CreateVersion7(), "Second office", [named.Id, unnamed.Id], "Test"));

        var holes = await ReadHolesAsync(team);
        holes.Items.Select(hole => (hole.Hole.Id, hole.Road, hole.LastLetter?.Office)).ShouldBe(
        [
            (raised.Id, null, null),
            (unnamed.Id, null, "Second office"),
            (named.Id, "Invented Road", "Second office"),
        ], ignoreOrder: true);
        var first = await ReadHolesAsync(team, "?size=2");
        first.HasMore.ShouldBeTrue();
        var rest = await ReadHolesAsync(team, $"?size=2&after={first.Items[^1].Hole.Id}");
        rest.HasMore.ShouldBeFalse();
        first.Items.Concat(rest.Items).Select(hole => hole.Hole.Id).ShouldBe(holes.Items.Select(hole => hole.Hole.Id));
    }

    [Fact]
    public async Task A_letter_sent_twice_is_kept_once_and_letters_come_newest_first()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var hole = await team.AddAsync(Hole());
        var letter = new KeepRoadLetter(Guid.CreateVersion7(), " Invented office ", [hole.Id, hole.Id], "Test");

        var kept = await SendAsync(team, letter);
        app.Clock.Move(TimeSpan.FromMinutes(1));
        (await SendAsync(team, letter)).SentAt.ShouldBe(kept.SentAt, TimeSpan.FromMilliseconds(1));
        (kept.Office, kept.Holes.Single()).ShouldBe(("Invented office", hole.Id));
        (await CodesAsync(team, letter with { Office = "Other" })).ShouldBe([RoadLetterErrorCodes.AlreadyThere]);
        var next = await SendAsync(team, letter with { Id = Guid.CreateVersion7() });

        (await ReadLettersAsync(team)).Items.Select(item => item.Id).ShouldBe([next.Id, kept.Id]);
        (await ReadLettersAsync(team, $"?after={next.Id}&size=1")).Items.Select(item => item.Id).ShouldBe([kept.Id]);
        (await ReadLettersAsync(team, "?size=1")).HasMore.ShouldBeTrue();
    }

    [Fact]
    public async Task A_wrong_letter_is_refused_with_a_reason()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var hole = await team.AddAsync(Hole());
        var good = new KeepRoadLetter(Guid.CreateVersion7(), "Invented office", [hole.Id], "Test");

        (await CodesAsync(team, good with { Id = Guid.Empty })).ShouldBe([RequestErrorCodes.Required]);
        (await CodesAsync(team, good with { Office = " " })).ShouldBe([RequestErrorCodes.Required]);
        (await CodesAsync(team, good with { Office = new string('a', 121) })).ShouldBe([RequestErrorCodes.TooLong]);
        (await CodesAsync(team, good with { Holes = null })).ShouldBe([RequestErrorCodes.Required]);
        (await CodesAsync(team, good with { Holes = [] })).ShouldBe([RequestErrorCodes.Required]);
        (await CodesAsync(team, good with { Holes = [.. Enumerable.Repeat(hole.Id, PageSize.Maximum + 1)] }))
            .ShouldBe([RequestErrorCodes.OutOfRange]);
        (await CodesAsync(team, good with { Holes = [hole.Id, Guid.CreateVersion7()] })).ShouldBe([RoadLetterErrorCodes.UnknownHole]);
        (await CodesAsync(team, good with { Holes = [Guid.Empty] })).ShouldBe([RoadLetterErrorCodes.UnknownHole]);
        (await ReadLettersAsync(team)).Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task Only_people_with_the_right_note_a_letter()
    {
        await using var app = new LiveApp(containers);
        using var viewer = app.SignIn(Permissions.ViewDangers);
        using var guest = app.CreateClient();
        var letter = new KeepRoadLetter(Guid.CreateVersion7(), "Invented office", [Guid.CreateVersion7()], "Test");

        (await viewer.PostAsJsonAsync(Letters, letter, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ReadHolesAsync(viewer)).Items.ShouldBeEmpty();
        (await guest.GetAsync(Letters, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await guest.GetAsync($"{Letters}/holes", Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static async Task<RoadLetterView> SendAsync(HttpClient team, KeepRoadLetter letter) =>
        await (await team.PostAsJsonAsync(Letters, letter, Token)).ReadAsync<RoadLetterView>();

    private static async Task<string[]> CodesAsync(HttpClient team, KeepRoadLetter letter) =>
        [.. await (await team.PostAsJsonAsync(Letters, letter, Token)).ReadCodesAsync()];

    private static async Task<Page<SeriousHole>> ReadHolesAsync(HttpClient team, string query = "") =>
        await (await team.GetAsync($"{Letters}/holes{query}", Token)).ReadAsync<Page<SeriousHole>>();

    private static async Task<Page<RoadLetterView>> ReadLettersAsync(HttpClient team, string query = "") =>
        await (await team.GetAsync($"{Letters}{query}", Token)).ReadAsync<Page<RoadLetterView>>();
}
