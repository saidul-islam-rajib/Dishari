using System.Net;
using System.Net.Http.Json;
using Platform.Application;
using Platform.Support.Application.Access;
using Platform.Support.Application.Numbers;
using Platform.Support.Domain.Numbers;
using Platform.Support.Tests.Running;
using Platform.Testing;

namespace Platform.Support.Tests.Numbers;

public sealed class NumberTests(Containers containers)
{
    private const string Path = "/admin/numbers";
    private const string Invented = "01000000001";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_unchecked_number_never_leaves_the_server()
    {
        await using var app = new SupportApp(containers);
        using var team = SignIn(app);
        using var phone = app.CreateClient();
        var saved = await SaveAsync(team, Create());
        saved.NeedsCheck.ShouldBeTrue();
        (await ReadAsync(phone)).ShouldBeEmpty();

        var known = await CheckAsync(team, saved);
        known.NeedsCheck.ShouldBeFalse();
        var shown = (await ReadAsync(phone)).ShouldHaveSingleItem();
        shown.Number.ShouldBe(Invented);
        shown.Hours.ShouldBe(new OpenHours(new TimeOnly(9, 0), new TimeOnly(17, 0)));
        shown.CheckedAt.ShouldBe(app.Clock.GetUtcNow(), TimeSpan.FromSeconds(5));

        var changed = await SaveAsync(team, Create(known) with { Number = "01000000002" });
        changed.CheckedAt.ShouldBeNull();
        (await ReadAsync(phone)).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_new_order_keeps_the_check_and_an_old_check_is_marked_but_still_shown()
    {
        await using var app = new SupportApp(containers);
        using var team = SignIn(app);
        using var phone = app.CreateClient();
        var first = await CheckAsync(team, await SaveAsync(team, Create() with { Place = 1 }));
        await CheckAsync(team, await SaveAsync(team, Create() with { Place = 2, Number = "999", Office = "Test office" }));

        (await SaveAsync(team, Create(first) with { Place = 3 })).CheckedAt.ShouldNotBeNull();
        (await ReadAsync(phone)).Select(number => number.Number).ShouldBe(["999", Invented]);

        app.Clock.Move(TimeSpan.FromDays(89));
        (await ListAsync(team)).ShouldAllBe(number => !number.NeedsCheck);
        app.Clock.Move(TimeSpan.FromDays(2));
        (await ListAsync(team)).ShouldAllBe(number => number.NeedsCheck);
        (await ReadAsync(phone)).Length.ShouldBe(2);
    }

    [Fact]
    public async Task Two_people_at_once_never_write_over_each_other()
    {
        await using var app = new SupportApp(containers);
        using var team = SignIn(app);
        var saved = await SaveAsync(team, Create());
        await SaveAsync(team, Create(saved) with { Office = "Another office" });

        (await CodesAsync(PutAsync(team, Create(saved)))).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
        (await CodesAsync(PostAsync(team, "check", new CheckNumber(saved.Id, saved.Version, "Called"))))
            .ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
        (await CodesAsync(PostAsync(team, "remove", new RemoveNumber(saved.Id, saved.Version, "Closed"))))
            .ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
        (await CodesAsync(PutAsync(team, Create()))).ShouldBe([NumberErrorCodes.Known]);
    }

    [Fact]
    public async Task A_removed_number_is_gone_from_phones()
    {
        await using var app = new SupportApp(containers);
        using var team = SignIn(app);
        using var phone = app.CreateClient();
        var known = await CheckAsync(team, await SaveAsync(team, Create()));

        (await PostAsync(team, "remove", new RemoveNumber(known.Id, known.Version, "Closed"))).EnsureSuccessStatusCode();

        (await ReadAsync(phone)).ShouldBeEmpty();
        (await CodesAsync(PostAsync(team, "check", new CheckNumber(known.Id, known.Version, "Called"))))
            .ShouldBe([NumberErrorCodes.Unknown]);
    }

    [Theory]
    [InlineData("12")]
    [InlineData("1234567890123456")]
    [InlineData("call me")]
    [InlineData("tel:999")]
    public async Task A_number_that_no_phone_can_call_is_refused(string number)
    {
        await using var app = new SupportApp(containers);
        using var team = SignIn(app);

        (await CodesAsync(PutAsync(team, Create() with { Number = number }))).ShouldBe([RequestErrorCodes.WrongFormat]);
    }

    [Fact]
    public async Task A_number_needs_an_office_a_source_a_reason_and_real_hours()
    {
        await using var app = new SupportApp(containers);
        using var team = SignIn(app);
        var noon = new TimeOnly(12, 0);

        (await CodesAsync(PutAsync(team, Create() with { Office = " ", Source = null, Number = null })))
            .ShouldBe([RequestErrorCodes.Required, RequestErrorCodes.Required, RequestErrorCodes.Required]);
        (await CodesAsync(PutAsync(team, Create() with { Office = new string('a', SaveNumberValidator.LongestText + 1) })))
            .ShouldBe([RequestErrorCodes.TooLong]);
        (await CodesAsync(PutAsync(team, Create() with { Hours = new OpenHours(noon, noon) }))).ShouldBe([RequestErrorCodes.WrongFormat]);
        (await CodesAsync(PutAsync(team, Create() with { Place = -1 }))).ShouldBe([RequestErrorCodes.OutOfRange]);
        (await CodesAsync(PutAsync(team, Create() with { Reason = null }))).ShouldBe([RequestErrorCodes.Required]);
    }

    [Fact]
    public async Task Only_people_with_the_right_see_and_change_the_list()
    {
        await using var app = new SupportApp(containers);
        using var guest = app.CreateClient();
        using var viewer = app.SignIn(Permissions.ViewNumbers);

        (await guest.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ListAsync(viewer)).ShouldBeEmpty();
        (await PutAsync(viewer, Create())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static HttpClient SignIn(SupportApp app) => app.SignIn(Permissions.ViewNumbers, Permissions.ChangeNumbers);

    [Fact]
    public async Task A_road_office_names_its_roads_and_a_change_needs_a_new_check()
    {
        await using var app = new SupportApp(containers);
        using var team = SignIn(app);
        using var phone = app.CreateClient();
        var office = Create() with { Kind = NumberKind.RoadOffice, Roads = [" Invented Road ", "invented road", "Drawn Street"] };
        var saved = await CheckAsync(team, await SaveAsync(team, office));
        saved.Roads.ShouldBe(["Invented Road", "Drawn Street"]);
        (await ReadAsync(phone)).ShouldHaveSingleItem().Roads.ShouldBe(saved.Roads);

        var same = Create(saved) with { Kind = NumberKind.RoadOffice, Roads = saved.Roads };
        (await SaveAsync(team, same)).CheckedAt.ShouldNotBeNull();
        (await SaveAsync(team, same with { Version = same.Version + 1, Roads = ["Drawn Street"] })).CheckedAt.ShouldBeNull();
    }

    [Fact]
    public async Task Wrong_roads_are_refused()
    {
        await using var app = new SupportApp(containers);
        using var team = SignIn(app);
        var office = Create() with { Kind = NumberKind.RoadOffice };
        (await CodesAsync(PutAsync(team, office with { Roads = [" "] }))).ShouldBe([RequestErrorCodes.WrongFormat]);
        (await CodesAsync(PutAsync(team, office with { Roads = [new string('a', SaveNumberValidator.LongestText + 1)] })))
            .ShouldBe([RequestErrorCodes.TooLong]);
        (await CodesAsync(PutAsync(team, office with { Roads = [.. Enumerable.Range(0, SaveNumberValidator.MostRoads + 1).Select(road => $"{road}")] })))
            .ShouldBe([RequestErrorCodes.TooLong]);
        (await CodesAsync(PutAsync(team, office with { Kind = NumberKind.Police, Roads = ["Invented Road"] })))
            .ShouldBe([RequestErrorCodes.WrongFormat]);
    }

    private static SaveNumber Create(NumberForTeam? known = null) => new()
    {
        Id = known?.Id ?? Guid.CreateVersion7(),
        Kind = NumberKind.Hospital,
        Office = "Invented hospital",
        Number = Invented,
        Source = "Called by the team",
        Hours = new OpenHours(new TimeOnly(9, 0), new TimeOnly(17, 0)),
        Version = known?.Version ?? 0,
        Reason = "Test",
    };

    private static async Task<EmergencyNumber[]> ReadAsync(HttpClient phone) =>
        await (await phone.GetAsync("/numbers", Token)).ReadAsync<EmergencyNumber[]>();

    private static async Task<NumberForTeam[]> ListAsync(HttpClient team) =>
        await (await team.GetAsync(Path, Token)).ReadAsync<NumberForTeam[]>();

    private static async Task<NumberForTeam> SaveAsync(HttpClient team, SaveNumber number) =>
        await (await PutAsync(team, number)).ReadAsync<NumberForTeam>();

    private static async Task<NumberForTeam> CheckAsync(HttpClient team, NumberForTeam number) =>
        await (await PostAsync(team, "check", new CheckNumber(number.Id, number.Version, "Called"))).ReadAsync<NumberForTeam>();

    private static Task<HttpResponseMessage> PutAsync(HttpClient team, SaveNumber number) =>
        team.PutAsJsonAsync(Path, number, Responses.Format, Token);

    private static Task<HttpResponseMessage> PostAsync<T>(HttpClient team, string step, T body) =>
        team.PostAsJsonAsync($"{Path}/{step}", body, Token);

    private static async Task<string[]> CodesAsync(Task<HttpResponseMessage> answer) => await (await answer).ReadCodesAsync();
}
