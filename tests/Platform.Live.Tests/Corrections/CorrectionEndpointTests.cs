using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Dangers;
using Platform.Live.Application.Access;
using Platform.Live.Application.Corrections;
using Platform.Live.Application.Dangers;
using Platform.Live.Application.Roads;
using Platform.Live.Domain.Corrections;
using Platform.Live.Domain.Roads;
using Platform.Live.Tests.Dangers;
using Platform.Live.Tests.Running;
using Platform.Testing;

namespace Platform.Live.Tests.Corrections;

public sealed class CorrectionEndpointTests(Containers containers)
{
    private const string Landmarks = "/admin/landmarks";
    private const string Admin = "/admin/corrections";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_corrected_hole_moves_and_turns_only_after_the_team_agrees()
    {
        await using var app = new LiveApp(containers);
        using var team = SignInTeam(app);
        using var rider = app.SignIn();
        var hole = await team.AddAsync(DangerSamples.Hole());
        var sent = Moved(CorrectedThing.Danger, hole.Id, 23.7805) with { OtherSide = true, Note = " It is by the gate. " };

        (await SendAsync(rider, sent)).ShouldBeEmpty();
        (await SendAsync(rider, sent)).ShouldBeEmpty();
        (await team.ReadDangerAsync(hole.Id)).Version.ShouldBe(hole.Version);

        var waiting = (await ListAsync(team)).ShouldHaveSingleItem();
        (waiting.Note, waiting.OtherSide, waiting.Before!.Name).ShouldBe(("It is by the gate.", true, "pothole"));
        waiting.Metres!.Value.ShouldBe(55.6, 0.5);

        (await DecideAsync(team, sent.Id, true)).ShouldBeEmpty();
        var moved = (await team.ReadHistoryAsync(hole.Id)).Length;
        moved.ShouldBe(2);
        var known = await FindAsync(app, hole.Id);
        (known.Place.Latitude, known.Direction).ShouldBe((23.7805, 270));
        (await ListAsync(team)).ShouldBeEmpty();
        (await DecideAsync(team, sent.Id, false)).ShouldBe([CorrectionErrorCodes.Decided]);
    }

    [Fact]
    public async Task A_refused_correction_changes_nothing_and_forgets_who_sent_it()
    {
        await using var app = new LiveApp(containers);
        using var team = SignInTeam(app);
        using var rider = app.SignIn();
        var hole = await team.AddAsync(DangerSamples.Hole());
        var sent = Moved(CorrectedThing.Danger, hole.Id, 23.7805) with { Note = "Private words" };
        await SendAsync(rider, sent);

        (await DecideAsync(team, sent.Id, false)).ShouldBeEmpty();

        (await team.ReadDangerAsync(hole.Id)).Version.ShouldBe(hole.Version);
        var kept = await app.UseAsync(services =>
            services.GetRequiredService<ICorrectionStore>().FindAsync(new PlaceCorrectionId(sent.Id), Token));
        (kept!.State, kept.AccountId, kept.Note).ShouldBe((CorrectionState.Refused, null, null));
        kept.DecidedBy.ShouldNotBeNull();
        kept.DecidedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task A_landmark_moves_takes_a_new_name_and_a_missing_one_is_added()
    {
        await using var app = new LiveApp(containers);
        using var team = SignInTeam(app);
        using var rider = app.SignIn();
        var id = Guid.CreateVersion7();
        (await team.PutAsJsonAsync(Landmarks, new SaveLandmark(id, "Invented Tower", 23.78, 90.4, 0, "Test"), Token)).EnsureSuccessStatusCode();
        var moved = Moved(CorrectedThing.Landmark, id, 23.781);
        var renamed = Moved(CorrectedThing.Landmark, id, 23.781) with { Name = " Invented Gate " };
        var missing = Moved(CorrectedThing.NewLandmark, null, 23.79) with { Name = "Invented Market" };

        foreach (var correction in new[] { moved, renamed, missing })
        {
            (await SendAsync(rider, correction)).ShouldBeEmpty();
            (await DecideAsync(team, correction.Id, true)).ShouldBeEmpty();
        }

        var known = await (await team.GetAsync(Landmarks, Token)).ReadAsync<LandmarkView[]>();
        known.Select(landmark => (landmark.Name, landmark.Latitude)).ShouldBe(
            [("Invented Gate", 23.781), ("Invented Market", 23.79)], ignoreOrder: true);
    }

    [Fact]
    public async Task A_wrong_correction_is_refused_with_a_reason()
    {
        await using var app = new LiveApp(containers);
        using var team = SignInTeam(app);
        using var rider = app.SignIn();
        var hole = await team.AddAsync(DangerSamples.Hole());
        var bump = await team.AddAsync(DangerSamples.Other("speed_breaker", 23.785));
        var good = Moved(CorrectedThing.Danger, hole.Id, 23.7805);

        (await SendAsync(rider, good with { Id = Guid.Empty })).ShouldBe([RequestErrorCodes.Required]);
        (await SendAsync(rider, good with { SubjectId = null })).ShouldBe([RequestErrorCodes.Required]);
        (await SendAsync(rider, good with { Latitude = null })).ShouldBe([RequestErrorCodes.Required]);
        (await SendAsync(rider, good with { Longitude = null })).ShouldBe([RequestErrorCodes.Required]);
        (await SendAsync(rider, good with { Name = new string('a', 81) })).ShouldBe([RequestErrorCodes.TooLong]);
        (await SendAsync(rider, good with { Note = new string('a', 501) })).ShouldBe([RequestErrorCodes.TooLong]);
        (await SendAsync(rider, good with { Thing = CorrectedThing.NewLandmark, Name = " " })).ShouldBe([RequestErrorCodes.Required]);
        (await SendAsync(rider, good with { Latitude = 1 })).ShouldBe([RoadErrorCodes.LandmarkOutside]);
        (await SendAsync(rider, good with { Latitude = 400 })).ShouldBe([RoadErrorCodes.LandmarkOutside]);
        (await SendAsync(rider, good with { SubjectId = Guid.NewGuid() })).ShouldBe([CorrectionErrorCodes.Outdated]);
        (await SendAsync(rider, good with { Thing = CorrectedThing.Landmark })).ShouldBe([CorrectionErrorCodes.Outdated]);
        (await SendAsync(rider, good with { Latitude = 23.79 })).ShouldBe([CorrectionErrorCodes.TooFar]);
        (await SendAsync(rider, good with { Latitude = 23.78 })).ShouldBe([CorrectionErrorCodes.Unchanged]);
        (await SendAsync(rider, good with { SubjectId = bump.Id, Latitude = 23.785, OtherSide = true }))
            .ShouldBe([CorrectionErrorCodes.Unchanged]);
        (await ListAsync(team)).ShouldBeEmpty();
    }

    [Fact]
    public async Task One_person_can_send_only_so_many_in_a_day()
    {
        await using var app = new LiveApp(containers);
        using var rider = app.SignIn();
        using var other = app.SignIn();
        var missing = Moved(CorrectedThing.NewLandmark, null, 23.79) with { Name = "Invented Market" };

        for (var sent = 0; sent < 10; sent++)
        {
            (await SendAsync(rider, missing with { Id = Guid.CreateVersion7() })).ShouldBeEmpty();
        }

        (await SendAsync(rider, missing with { Id = Guid.CreateVersion7() })).ShouldBe([CorrectionErrorCodes.TooMany]);
        (await SendAsync(other, missing with { Id = Guid.CreateVersion7() })).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_place_that_is_gone_can_only_be_refused()
    {
        await using var app = new LiveApp(containers);
        using var team = SignInTeam(app);
        using var rider = app.SignIn();
        var hole = await team.AddAsync(DangerSamples.Hole());
        var id = Guid.CreateVersion7();
        (await team.PutAsJsonAsync(Landmarks, new SaveLandmark(id, "Invented Tower", 23.78, 90.4, 0, "Test"), Token)).EnsureSuccessStatusCode();
        var ofHole = Moved(CorrectedThing.Danger, hole.Id, 23.7805);
        var ofLandmark = Moved(CorrectedThing.Landmark, id, 23.781);
        await SendAsync(rider, ofHole);
        await SendAsync(rider, ofLandmark);
        (await team.RepairAsync(hole)).EnsureSuccessStatusCode();
        (await team.PostAsJsonAsync($"{Landmarks}/remove", new RemoveLandmark(id, 1, "Test"), Token)).EnsureSuccessStatusCode();

        (await ListAsync(team)).ShouldAllBe(waiting => waiting.Before == null && waiting.Metres == null);

        foreach (var correction in new[] { ofHole, ofLandmark })
        {
            (await DecideAsync(team, correction.Id, true)).ShouldBe([CorrectionErrorCodes.Outdated]);
            (await DecideAsync(team, correction.Id, false)).ShouldBeEmpty();
        }

        (await DecideAsync(team, Guid.NewGuid(), true)).ShouldBe([CorrectionErrorCodes.Unknown]);
    }

    [Fact]
    public async Task Only_people_with_the_right_may_send_look_and_decide()
    {
        await using var app = new LiveApp(containers);
        using var stranger = app.CreateClient();
        using var rider = app.SignIn();
        var correction = Moved(CorrectedThing.NewLandmark, null, 23.79) with { Name = "Invented Market" };

        (await stranger.PostAsJsonAsync("/corrections", correction, Responses.Format, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await rider.GetAsync(Admin, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await rider.PostAsJsonAsync($"{Admin}/decide", new DecideCorrection(correction.Id, true, "Test"), Token))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static HttpClient SignInTeam(LiveApp app) => app.SignIn(
        Permissions.ViewDangers, Permissions.ChangeDangers, Permissions.ChangeRoads, Permissions.DecideCorrections);

    private static SendCorrection Moved(CorrectedThing thing, Guid? subject, double latitude) =>
        new(Guid.CreateVersion7(), thing, subject, null, latitude, 90.4, false, null);

    private static async Task<string[]> SendAsync(HttpClient rider, SendCorrection correction)
    {
        using var answer = await rider.PostAsJsonAsync("/corrections", correction, Responses.Format, Token);
        return answer.IsSuccessStatusCode ? [] : [.. await answer.ReadCodesAsync()];
    }

    private static async Task<string[]> DecideAsync(HttpClient team, Guid id, bool isRight)
    {
        using var answer = await team.PostAsJsonAsync($"{Admin}/decide", new DecideCorrection(id, isRight, "Test"), Token);
        return answer.IsSuccessStatusCode ? [] : [.. await answer.ReadCodesAsync()];
    }

    private static async Task<CorrectionView[]> ListAsync(HttpClient team) =>
        await (await team.GetAsync(Admin, Token)).ReadAsync<CorrectionView[]>();

    private static Task<DangerDetails> FindAsync(LiveApp app, Guid id) => app.UseAsync(async services =>
        (await services.GetRequiredService<IDangerStore>().FindAsync(new(id), Token))!.Facts.Details);
}
