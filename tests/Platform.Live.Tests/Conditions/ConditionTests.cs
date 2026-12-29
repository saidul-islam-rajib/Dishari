using System.Net;
using System.Net.Http.Json;
using Platform.Application;
using Platform.Dangers;
using Platform.Live.Application.Access;
using Platform.Live.Application.Conditions;
using Platform.Live.Application.HoleMap;
using Platform.Live.Domain;
using Platform.Live.Domain.Conditions;
using Platform.Live.Infrastructure.Conditions;
using Platform.Live.Tests.Running;
using Platform.Testing;

namespace Platform.Live.Tests.Conditions;

public sealed class ConditionTests(Containers containers)
{
    private const string Path = "/admin/conditions";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rain_reaches_phones_with_its_end_time_and_ends_by_itself()
    {
        await using var app = new LiveApp(containers);
        using var team = SignIn(app);
        using var phone = app.CreateClient();
        (await ReadIndexAsync(phone)).Conditions.ShouldBeEmpty();

        var rain = await (await SwitchAsync(team, "rain", minutes: 30)).ReadAsync<ConditionView>();
        rain.On.ShouldBeTrue();
        var sent = (await ReadIndexAsync(phone)).Conditions.ShouldHaveSingleItem();
        sent.Key.ShouldBe("rain");
        sent.EndsAt.ShouldBe(rain.EndsAt!.Value, TimeSpan.FromMilliseconds(1));

        app.Clock.Move(TimeSpan.FromMinutes(31));
        (await ReadIndexAsync(phone)).Conditions.ShouldBeEmpty();
        var ended = (await ReadAsync(team)).Single(condition => condition.Key == "rain");
        ended.On.ShouldBeFalse();
        ended.EndsAt.ShouldBeNull();
        (await SwitchAsync(team, "rain", minutes: 30, version: 1)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Two_conditions_are_on_together_and_end_apart()
    {
        await using var app = new LiveApp(containers);
        using var team = SignIn(app);
        using var phone = app.CreateClient();
        await (await SwitchAsync(team, "rain", minutes: 30)).ReadAsync<ConditionView>();
        await (await SwitchAsync(team, "fog")).ReadAsync<ConditionView>();
        (await ReadIndexAsync(phone)).Conditions.Select(condition => condition.Key).ShouldBe(["fog", "rain"]);

        await (await SwitchAsync(team, "fog", on: false, version: 1)).ReadAsync<ConditionView>();
        (await ReadIndexAsync(phone)).Conditions.Select(condition => condition.Key).ShouldBe(["rain"]);
    }

    [Fact]
    public async Task Wrong_switches_are_refused()
    {
        await using var app = new LiveApp(containers);
        using var team = SignIn(app);

        (await CodesAsync(SwitchAsync(team, "snow"))).ShouldBe([ConditionErrorCodes.Unknown]);
        (await CodesAsync(SwitchAsync(team, "rain", minutes: 9))).ShouldBe([ConditionErrorCodes.WrongTime]);
        (await CodesAsync(SwitchAsync(team, "rain", minutes: 1441))).ShouldBe([ConditionErrorCodes.WrongTime]);
        (await CodesAsync(SwitchAsync(team, "rain", on: false))).ShouldBe([ConditionErrorCodes.AlreadyOff]);
        (await CodesAsync(SwitchAsync(team, "rain", version: 3))).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
        (await CodesAsync(SwitchAsync(team, "rain", reason: ""))).ShouldBe([RequestErrorCodes.Required]);
    }

    [Fact]
    public async Task Only_people_with_the_right_switch_conditions()
    {
        await using var app = new LiveApp(containers);
        using var guest = app.CreateClient();
        using var viewer = app.SignIn(Permissions.ViewDangers);

        (await guest.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ReadAsync(viewer)).Select(condition => condition.Key).ShouldBe(["rain", "fog", "dust", "power_cut"]);
        (await SwitchAsync(viewer, "rain")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public void A_wrong_file_stops_the_start()
    {
        var rain = new ConditionDefinition
        {
            Key = "rain",
            Minutes = new TimeLimits(60, 10, 100),
            Texts = new Dictionary<string, ConditionText> { ["en"] = new("Rain") },
        };

        new ConditionFile([rain]).All.ShouldHaveSingleItem();
        Should.Throw<InvalidOperationException>(() => new ConditionFile([rain, rain]));
        Should.Throw<InvalidOperationException>(() => new ConditionFile([rain with { Key = " " }]));
        Should.Throw<InvalidOperationException>(() => new ConditionFile([rain with { Minutes = new TimeLimits(5, 10, 100) }]));
        Should.Throw<InvalidOperationException>(
            () => new ConditionFile([rain with { Texts = new Dictionary<string, ConditionText> { ["en"] = new("") } }]));
    }

    private static HttpClient SignIn(LiveApp app) => app.SignIn(Permissions.ViewDangers, Permissions.ChangeConditions);

    private static async Task<HoleMapIndex> ReadIndexAsync(HttpClient phone) =>
        await (await phone.GetAsync("/hole-map", Token)).ReadAsync<HoleMapIndex>();

    private static async Task<ConditionView[]> ReadAsync(HttpClient team) =>
        await (await team.GetAsync(Path, Token)).ReadAsync<ConditionView[]>();

    private static async Task<string[]> CodesAsync(Task<HttpResponseMessage> answer) => await (await answer).ReadCodesAsync();

    private static Task<HttpResponseMessage> SwitchAsync(
        HttpClient team,
        string key,
        bool on = true,
        int? minutes = null,
        int version = 0,
        string reason = "Test") =>
        team.PutAsJsonAsync(Path, new SwitchCondition(key, on, minutes, version, reason), Token);
}
