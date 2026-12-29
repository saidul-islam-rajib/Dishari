using System.Net;
using System.Net.Http.Json;
using Platform.Application;
using Platform.Dangers;
using Platform.Live.Application.Access;
using Platform.Live.Application.DangerTypes;
using Platform.Live.Domain.DangerTypes;
using Platform.Live.Tests.Running;
using Platform.Testing;

namespace Platform.Live.Tests.DangerTypes;

public sealed class DangerTypeTests(LiveApp app) : IClassFixture<LiveApp>
{
    private const string Path = "/admin/danger-types";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_type_is_switched_off_for_everyone_and_on_again()
    {
        using var phone = app.CreateClient();
        using var admin = SignInAdmin();
        var before = await phone.GetAsync("/danger-types", Token);
        (await before.ReadAsync<DangerTypeView[]>()).Single(type => type.Key == "loose_sand").On.ShouldBeTrue();

        var off = await ChangeAsync(admin, "loose_sand", on: false, recheck: 48);
        off.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var again = new HttpRequestMessage(HttpMethod.Get, "/danger-types");
        again.Headers.IfNoneMatch.Add(before.Headers.ETag!);
        (await (await phone.SendAsync(again, Token)).ReadAsync<DangerTypeView[]>())
            .Single(type => type.Key == "loose_sand").On.ShouldBeFalse();

        (await ChangeAsync(admin, "loose_sand", on: true, recheck: 48, version: 1)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync(admin, "loose_sand")).Version.ShouldBe(2);
    }

    [Fact]
    public async Task A_serious_type_says_that_it_cant_be_muted()
    {
        using var phone = app.CreateClient();
        var types = await (await phone.GetAsync("/danger-types", Token)).ReadAsync<DangerTypeView[]>();

        types.Single(type => type.Key == "open_manhole").CanBeMuted.ShouldBeFalse();
        types.Single(type => type.Key == "speed_breaker").CanBeMuted.ShouldBeTrue();
    }

    [Fact]
    public async Task Times_change_only_inside_their_limits_and_only_where_a_type_has_them()
    {
        using var admin = SignInAdmin();

        (await CodesAsync(admin, "construction", recheck: 0)).ShouldBe([DangerTypeErrorCodes.WrongTime]);
        (await CodesAsync(admin, "construction", recheck: 721)).ShouldBe([DangerTypeErrorCodes.WrongTime]);
        (await CodesAsync(admin, "construction", recheck: null)).ShouldBe([DangerTypeErrorCodes.WrongTime]);
        (await CodesAsync(admin, "construction", ends: 60, recheck: 48)).ShouldBe([DangerTypeErrorCodes.NoTime]);
        (await CodesAsync(admin, "construction", recheck: 48)).ShouldBe([DangerTypeErrorCodes.Unchanged]);
        (await ChangeAsync(admin, "construction", recheck: 720)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync(admin, "construction")).RecheckAfterHours.ShouldBe(720);
    }

    [Fact]
    public async Task An_unknown_type_an_old_version_and_a_missing_reason_are_refused()
    {
        using var admin = SignInAdmin();

        (await CodesAsync(admin, "ufo")).ShouldBe([DangerTypeErrorCodes.Unknown]);
        (await CodesAsync(admin, "other", on: false, recheck: 48, version: 7)).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
        (await CodesAsync(admin, "other", on: false, recheck: 48, reason: " ")).ShouldBe([RequestErrorCodes.Required]);
    }

    [Fact]
    public async Task Two_admins_who_change_a_type_together_never_both_win()
    {
        using var admin = SignInAdmin();
        var answers = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(_ => ChangeAsync(admin, "bridge_joint", on: false)));

        answers.Count(answer => answer.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        answers.Count(answer => answer.StatusCode == HttpStatusCode.Conflict).ShouldBe(3);
    }

    [Fact]
    public async Task Only_people_with_the_right_see_and_change_types()
    {
        using var guest = app.CreateClient();
        using var viewer = app.SignIn(Permissions.ViewDangers, Permissions.ChangeDangers);

        (await guest.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await viewer.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ChangeAsync(viewer, "bricks", on: false, recheck: 48)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private HttpClient SignInAdmin() => app.SignIn(Permissions.ViewDangers, Permissions.ChangeDangerTypes);

    private static async Task<DangerTypeForTeam> ReadAsync(HttpClient admin, string key) =>
        (await (await admin.GetAsync(Path, Token)).ReadAsync<DangerTypeForTeam[]>()).Single(type => type.Type.Key == key);

    private static async Task<string[]> CodesAsync(
        HttpClient admin,
        string key,
        bool on = true,
        int? ends = null,
        int? recheck = null,
        int version = 0,
        string reason = "Test") =>
        await (await ChangeAsync(admin, key, on, ends, recheck, version, reason)).ReadCodesAsync();

    private static Task<HttpResponseMessage> ChangeAsync(
        HttpClient admin,
        string key,
        bool on = true,
        int? ends = null,
        int? recheck = null,
        int version = 0,
        string reason = "Test") =>
        admin.PutAsJsonAsync(
            Path, new ChangeDangerType(key, on, ends, recheck, version, reason), Responses.Format, Token);
}
